using Aspire.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

var s3AccessKey = builder.AddParameter("s3-access-key", secret: true);
var s3SecretKey = builder.AddParameter("s3-secret-key", secret: true);
var jwtSigningKey = builder.AddParameter("jwt-signing-key", secret: true);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);

var db = postgres.AddDatabase("siteledgerdb");

var rustfs = builder.AddContainer("rustfs", "rustfs/rustfs", "latest")
    .WithVolume("siteledger-rustfs-data", "/data")
    .WithHttpEndpoint(port: 9000, targetPort: 9000, name: "s3")
    .WithHttpEndpoint(port: 9001, targetPort: 9001, name: "console")
    .WithEnvironment("RUSTFS_ACCESS_KEY", s3AccessKey)
    .WithEnvironment("RUSTFS_SECRET_KEY", s3SecretKey)
    .WithEnvironment("RUSTFS_ADDRESS", ":9000")
    .WithEnvironment("RUSTFS_CONSOLE_ADDRESS", ":9001")
    .WithEnvironment("RUSTFS_CONSOLE_ENABLE", "true")
    .WithLifetime(ContainerLifetime.Persistent);

var api = builder.AddDotnetProject("api", "../SiteLedger.Api/SiteLedger.Api.csproj")
    .WithReference(db)
    .WaitFor(db)
    .WaitFor(rustfs)
    .WithEnvironment("S3__Endpoint", "http://localhost:9000")
    .WithEnvironment("S3__Region", "us-east-1")
    .WithEnvironment("S3__BucketName", "siteledger-docs")
    .WithEnvironment("S3__AccessKey", s3AccessKey)
    .WithEnvironment("S3__SecretKey", s3SecretKey)
    .WithEnvironment("Jwt__Issuer", "SiteLedger")
    .WithEnvironment("Jwt__Audience", "SiteLedger.Client")
    .WithEnvironment("Jwt__SigningKey", jwtSigningKey)
    .WithEnvironment("SeedDemo", "true");

(OperatingSystem.IsWindows()
    ? builder.AddExecutable("web", "cmd", "../SiteLedger.Web", "/c", "npm", "run", "dev", "--", "--port", "5173", "--strictPort")
    : builder.AddExecutable("web", "npm", "../SiteLedger.Web", "run", "dev", "--", "--port", "5173", "--strictPort"))
    .WithHttpEndpoint(port: 5173, targetPort: 5173, name: "web", isProxied: false)
    .WithEnvironment("VITE_API_BASE_URL", api.GetEndpoint("http"))
    .WaitFor(api);

builder.Build().Run();