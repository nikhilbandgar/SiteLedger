using System.Security.Claims;
using System.Text;
using Amazon.Runtime;
using Amazon.S3;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using QuestPDF.Infrastructure;
using Scalar.AspNetCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Features.Access;
using SiteLedger.Api.Features.Audit;
using SiteLedger.Api.Features.Auth;
using SiteLedger.Api.Features.Boq;
using SiteLedger.Api.Features.Contractors;
using SiteLedger.Api.Features.DailyLogs;
using SiteLedger.Api.Features.Documents;
using SiteLedger.Api.Features.Exports;
using SiteLedger.Api.Features.Finance;
using SiteLedger.Api.Features.Materials;
using SiteLedger.Api.Features.Muster;
using SiteLedger.Api.Features.Procurement;
using SiteLedger.Api.Features.Projects;
using SiteLedger.Api.Features.Sites;
using SiteLedger.Api.Features.Snags;
using SiteLedger.Api.Infrastructure;
using SiteLedger.Api.Features.Hr;
using SiteLedger.Api.Features.Dashboard;
using SiteLedger.Api.Features.Equipment;

var builder = WebApplication.CreateBuilder(args);

QuestPDF.Settings.License = LicenseType.Community;

const string corsPolicy = "SiteLedgerCors";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://127.0.0.1:5173"];

builder.Services.AddCors(options =>
{
    options.AddPolicy(corsPolicy, policy =>
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("Content-Disposition"));
});

builder.AddServiceDefaults();
builder.Services.AddProblemDetails();

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<SiteAccessService>();
builder.Services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();

var pgConn = builder.Configuration.GetConnectionString("siteledgerdb");
builder.Services.AddDbContext<SiteLedgerDbContext>(options =>
    options.UseNpgsql(pgConn));
builder.EnrichNpgsqlDbContext<SiteLedgerDbContext>();

var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);
builder.Services.Configure<JwtOptions>(jwtSection);
builder.Services.AddSingleton<TokenService>();

var jwtOptions = jwtSection.Get<JwtOptions>();
if (jwtOptions is null || string.IsNullOrWhiteSpace(jwtOptions.SigningKey) || Encoding.UTF8.GetByteCount(jwtOptions.SigningKey) < 32)
{
    throw new InvalidOperationException("Jwt:SigningKey must be configured with at least 32 bytes.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(PolicyNames.OwnerOnly, p => p.RequireRole(
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin)))
    .AddPolicy(PolicyNames.Management, p => p.RequireRole(
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.ProjectManager)))
    .AddPolicy(PolicyNames.FinanceOrOwner, p => p.RequireRole(
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.Accountant)))
    .AddPolicy(PolicyNames.FieldWrite, p => p.RequireRole(
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.SiteEngineer)))
    .AddPolicy(PolicyNames.StoreWrite, p => p.RequireRole(
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.SiteEngineer),
        nameof(UserRole.Storekeeper),
        nameof(UserRole.PurchaseManager)))
    .AddPolicy(PolicyNames.FinanceView, p => p.RequireRole(
        nameof(UserRole.Owner),
        nameof(UserRole.SuperAdmin),
        nameof(UserRole.ProjectManager),
        nameof(UserRole.Accountant)));

builder.Services.Configure<S3Options>(builder.Configuration.GetSection(S3Options.SectionName));
builder.Services.AddSingleton<IAmazonS3>(sp =>
{
    var opts = sp.GetRequiredService<IOptions<S3Options>>().Value;
    var config = new AmazonS3Config
    {
        ServiceURL = opts.Endpoint,
        AuthenticationRegion = opts.Region,
        ForcePathStyle = true,
        RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
        ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
    };
    return new AmazonS3Client(opts.AccessKey, opts.SecretKey, config);
});
builder.Services.AddSingleton<IObjectStorageService, S3StorageService>();
builder.Services.AddHostedService<PendingUploadCleanupService>();
builder.Services.Configure<WhatsAppOptions>(builder.Configuration.GetSection("WhatsApp"));
builder.Services.AddHttpClient<WhatsAppCloudService>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseCors(corsPolicy);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();

    
}
await using var scope = app.Services.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<SiteLedgerDbContext>();
await db.Database.MigrateAsync();

if (app.Configuration.GetValue<bool>("SeedDemo") || args.Contains("--seed-demo"))
{
    await DemoDataSeeder.SeedAsync(app.Services);
    await DemoDataSeeder.SeedPhase2Async(app.Services);
    await DemoDataSeeder.SeedPhase3Async(app.Services);
    await DemoDataSeeder.SeedPhase4Async(app.Services);
}

app.UseAuthentication();

app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        var companyRaw = context.User.FindFirstValue("company_id");
        var userRaw = context.User.FindFirstValue("sub");
        var roleRaw = context.User.FindFirstValue("role");

        if (Guid.TryParse(companyRaw, out var companyId) &&
            Guid.TryParse(userRaw, out var userId) &&
            Enum.TryParse<UserRole>(roleRaw, out var role))
        {
            context.RequestServices.GetRequiredService<ITenantContext>().Set(companyId, userId, role);
        }
    }
    await next();
});

app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapAuthEndpoints();
app.MapSiteEndpoints();
app.MapBoqEndpoints();
app.MapDocumentEndpoints();
app.MapContractorEndpoints();
app.MapWorkOrderEndpoints();
app.MapDprEndpoints();
app.MapLabourMusterEndpoints();
app.MapSnagEndpoints();
app.MapAdvanceAndBillEndpoints();
app.MapExpenseEndpoints();
app.MapClientBillingEndpoints();
app.MapFinanceDashboardEndpoints();
app.MapMaterialEndpoints();
app.MapProcurementEndpoints();
app.MapInventoryEndpoints();
app.MapExportEndpoints();
app.MapAuditEndpoints();
app.MapProjectEndpoints();
app.MapExpenseCategoryEndpoints();
app.MapRbacEndpoints();
app.MapVendorEndpoints();
app.MapEmployeeEndpoints();
app.MapPayrollEndpoints();
app.MapPayslipPdfEndpoints();
app.MapDashboardEndpoints();
app.MapEquipmentEndpoints();

app.Run();