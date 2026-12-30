using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using SiteLedger.Api.Domain;
using SiteLedger.Api.Infrastructure;

namespace SiteLedger.Api.Features.Documents;

public sealed record CreateDocumentUploadRequest(
    string FileName,
    string ContentType,
    long SizeBytes,
    DocumentCategory Category,
    string? DrawingCode = null,
    string? Notes = null);

public static partial class DocumentEndpoints
{
    private const long MaxFileSizeBytes = 50L * 1024 * 1024;
    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    private static readonly HttpClient StorageUploadClient = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    })
    {
        Timeout = TimeSpan.FromMinutes(5)
    };

    [GeneratedRegex(@"[^a-zA-Z0-9._-]+")]
    private static partial Regex UnsafeFileNameChars();

    private static async Task AssignNextDrawingRevisionAsync(
        SiteLedgerDbContext db, SiteDocument doc, CancellationToken ct)
    {
        if (doc.Category != DocumentCategory.Drawing || doc.DrawingCode is null)
            return;

        var priorDrawings = await db.SiteDocuments
            .Where(d =>
                d.SiteId == doc.SiteId &&
                d.Id != doc.Id &&
                d.DrawingCode == doc.DrawingCode &&
                d.UploadStatus == DocumentUploadStatus.Uploaded)
            .ToListAsync(ct);

        var nextRevision = priorDrawings.Count == 0
            ? 1
            : priorDrawings.Max(d => d.RevisionNumber ?? 0) + 1;

        foreach (var old in priorDrawings.Where(d => d.RevisionStatus == DrawingRevisionStatus.Current))
            old.RevisionStatus = DrawingRevisionStatus.Superseded;

        doc.RevisionNumber = nextRevision;
        doc.RevisionStatus = DrawingRevisionStatus.Current;
    }

    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/documents")
            .WithTags("Site Documents")
            .RequireAuthorization();

        // Direct server-side upload: avoids browser-to-RustFS CORS preflights and orphaned PendingUpload rows
        group.MapPost("/upload", async (
            Guid siteId,
            HttpContext httpContext,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            IObjectStorageService storage,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var maxBody = httpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (maxBody is { IsReadOnly: false })
                maxBody.MaxRequestBodySize = MaxFileSizeBytes + (5L * 1024 * 1024);

            IFormCollection form;
            try
            {
                form = await httpContext.Request.ReadFormAsync(ct);
            }
            catch (Exception ex) when (ex is InvalidDataException or BadHttpRequestException)
            {
                return Results.BadRequest(new { error = "Invalid multipart upload request or file exceeds the 50 MB limit." });
            }

            var file = form.Files.GetFile("file");
            if (file is null || file.Length <= 0)
                return Results.BadRequest(new { error = "A non-empty file is required." });

            if (file.Length > MaxFileSizeBytes)
                return Results.BadRequest(new { error = "File size must be between 1 byte and 50 MB." });

            var normalizedContentType = string.IsNullOrWhiteSpace(file.ContentType)
                ? "application/octet-stream"
                : file.ContentType.Trim().ToLowerInvariant();

            if (!AllowedContentTypes.Contains(normalizedContentType))
                return Results.BadRequest(new { error = "Allowed content types: PDF, JPEG, PNG, WEBP." });

            if (!Enum.TryParse<DocumentCategory>(form["category"], ignoreCase: true, out var category) ||
                !Enum.IsDefined(category))
            {
                return Results.BadRequest(new { error = "Invalid document category." });
            }

            var drawingCodeRaw = form["drawingCode"].ToString();
            if (category == DocumentCategory.Drawing && string.IsNullOrWhiteSpace(drawingCodeRaw))
                return Results.BadRequest(new { error = "DrawingCode is required when Category is Drawing (e.g., STR-G01)." });

            var notesRaw = form["notes"].ToString();
            var docId = Guid.CreateVersion7();
            var safeFileName = UnsafeFileNameChars().Replace(Path.GetFileName(file.FileName), "_");
            var companyId = tenant.CompanyId!.Value;
            var objectKey = $"companies/{companyId}/sites/{siteId}/{category.ToString().ToLowerInvariant()}/{docId}/{safeFileName}";

            var uploadUrl = await storage.CreateUploadUrlAsync(objectKey, normalizedContentType, TimeSpan.FromMinutes(5), ct);

            try
            {
                await using var stream = file.OpenReadStream();
                using var content = new StreamContent(stream);
                content.Headers.ContentType = new MediaTypeHeaderValue(normalizedContentType);
                content.Headers.ContentLength = file.Length;

                using var putRequest = new HttpRequestMessage(HttpMethod.Put, uploadUrl) { Content = content };
                using var putResponse = await StorageUploadClient.SendAsync(putRequest, HttpCompletionOption.ResponseHeadersRead, ct);

                if (!putResponse.IsSuccessStatusCode)
                {
                    return Results.Problem(
                        title: "Storage upload failed",
                        detail: $"Object storage returned {(int)putResponse.StatusCode} {putResponse.ReasonPhrase}.",
                        statusCode: StatusCodes.Status502BadGateway);
                }
            }
            catch (HttpRequestException ex)
            {
                return Results.Problem(
                    title: "Storage unreachable",
                    detail: $"Could not upload file to object storage: {ex.Message}",
                    statusCode: StatusCodes.Status502BadGateway);
            }

            var doc = new SiteDocument
            {
                Id = docId,
                CompanyId = companyId,
                SiteId = siteId,
                FileName = safeFileName,
                ContentType = normalizedContentType,
                ObjectKey = objectKey,
                SizeBytes = file.Length,
                Category = category,
                UploadStatus = DocumentUploadStatus.Uploaded,
                UploadedAtUtc = DateTime.UtcNow,
                DrawingCode = category == DocumentCategory.Drawing ? drawingCodeRaw.Trim().ToUpperInvariant() : null,
                Notes = string.IsNullOrWhiteSpace(notesRaw) ? null : notesRaw.Trim(),
                UploadedByUserId = tenant.UserId!.Value
            };

            await AssignNextDrawingRevisionAsync(db, doc, ct);

            db.SiteDocuments.Add(doc);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/api/sites/{siteId}/documents", new
            {
                doc.Id,
                doc.FileName,
                uploadStatus = doc.UploadStatus.ToString(),
                doc.SizeBytes,
                doc.DrawingCode,
                doc.RevisionNumber,
                revisionStatus = doc.RevisionStatus?.ToString()
            });
        })
        .DisableAntiforgery()
        .RequireAuthorization(PolicyNames.FieldWrite);

        group.MapPost("/upload-url", async (
            Guid siteId,
            CreateDocumentUploadRequest req,
            ITenantContext tenant,
            SiteLedgerDbContext db,
            SiteAccessService access,
            IObjectStorageService storage,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            if (!AllowedContentTypes.Contains(req.ContentType))
                return Results.BadRequest(new { error = "Allowed content types: PDF, JPEG, PNG, WEBP." });

            if (req.SizeBytes <= 0 || req.SizeBytes > MaxFileSizeBytes)
                return Results.BadRequest(new { error = "SizeBytes must be between 1 byte and 50 MB." });

            if (req.Category == DocumentCategory.Drawing && string.IsNullOrWhiteSpace(req.DrawingCode))
                return Results.BadRequest(new { error = "DrawingCode is required when Category is Drawing (e.g., STR-G01)." });

            var docId = Guid.CreateVersion7();
            var safeFileName = UnsafeFileNameChars().Replace(Path.GetFileName(req.FileName), "_");
            var companyId = tenant.CompanyId!.Value;
            var objectKey = $"companies/{companyId}/sites/{siteId}/{req.Category.ToString().ToLowerInvariant()}/{docId}/{safeFileName}";

            var doc = new SiteDocument
            {
                Id = docId,
                CompanyId = companyId,
                SiteId = siteId,
                FileName = safeFileName,
                ContentType = req.ContentType.ToLowerInvariant(),
                ObjectKey = objectKey,
                SizeBytes = req.SizeBytes,
                Category = req.Category,
                UploadStatus = DocumentUploadStatus.PendingUpload,
                DrawingCode = req.DrawingCode?.Trim().ToUpperInvariant(),
                Notes = req.Notes?.Trim(),
                UploadedByUserId = tenant.UserId!.Value
            };

            db.SiteDocuments.Add(doc);
            await db.SaveChangesAsync(ct);

            var ttl = TimeSpan.FromMinutes(10);
            var uploadUrl = await storage.CreateUploadUrlAsync(objectKey, doc.ContentType, ttl, ct);

            return Results.Ok(new
            {
                documentId = doc.Id,
                doc.ObjectKey,
                uploadUrl,
                expiresAtUtc = DateTime.UtcNow.Add(ttl)
            });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        group.MapPost("/{documentId:guid}/complete", async (
            Guid siteId,
            Guid documentId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            IObjectStorageService storage,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var doc = await db.SiteDocuments
                .FirstOrDefaultAsync(d => d.SiteId == siteId && d.Id == documentId, ct);
            if (doc is null) return Results.NotFound();

            var actualSize = await storage.GetObjectSizeIfExistsAsync(doc.ObjectKey, ct);
            if (actualSize is null)
                return Results.Conflict(new { error = "Uploaded object not found in storage yet." });

            doc.SizeBytes = actualSize.Value;
            doc.UploadStatus = DocumentUploadStatus.Uploaded;
            doc.UploadedAtUtc = DateTime.UtcNow;

            // Mark previous drawing revisions as Superseded atomically
            await AssignNextDrawingRevisionAsync(db, doc, ct);

            await db.SaveChangesAsync(ct);

            return Results.Ok(new
            {
                doc.Id,
                uploadStatus = doc.UploadStatus.ToString(),
                doc.SizeBytes,
                doc.DrawingCode,
                doc.RevisionNumber,
                revisionStatus = doc.RevisionStatus?.ToString()
            });
        }).RequireAuthorization(PolicyNames.FieldWrite);

        group.MapGet("/", async (
            Guid siteId,
            DocumentCategory? category,
            bool? currentDrawingsOnly,
            SiteLedgerDbContext db,
            SiteAccessService access,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var query = db.SiteDocuments.AsNoTracking()
                .Where(d => d.SiteId == siteId && d.UploadStatus == DocumentUploadStatus.Uploaded);

            if (category.HasValue)
                query = query.Where(d => d.Category == category.Value);

            if (currentDrawingsOnly == true)
                query = query.Where(d => d.RevisionStatus == null || d.RevisionStatus == DrawingRevisionStatus.Current);

            var items = await query
                .OrderByDescending(d => d.UploadedAtUtc)
                .Select(d => new
                {
                    d.Id,
                    d.FileName,
                    category = d.Category.ToString(),
                    d.SizeBytes,
                    d.DrawingCode,
                    d.RevisionNumber,
                    revisionStatus = d.RevisionStatus != null ? d.RevisionStatus.ToString() : null,
                    d.Notes,
                    d.UploadedAtUtc
                })
                .ToListAsync(ct);

            return Results.Ok(items);
        });

        group.MapGet("/{documentId:guid}/download-url", async (
            Guid siteId,
            Guid documentId,
            SiteLedgerDbContext db,
            SiteAccessService access,
            IObjectStorageService storage,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var doc = await db.SiteDocuments.AsNoTracking()
                .FirstOrDefaultAsync(d =>
                    d.SiteId == siteId &&
                    d.Id == documentId &&
                    d.UploadStatus == DocumentUploadStatus.Uploaded, ct);

            if (doc is null) return Results.NotFound();

            var ttl = TimeSpan.FromMinutes(10);
            var url = await storage.CreateDownloadUrlAsync(doc.ObjectKey, doc.FileName, ttl, ct);

            return Results.Ok(new { doc.Id, doc.FileName, downloadUrl = url, expiresAtUtc = DateTime.UtcNow.Add(ttl) });
        });
        group.MapGet("/{documentId:guid}/download", async (
            Guid siteId,
            Guid documentId,
            bool? inline,
            HttpContext httpContext,
            SiteLedgerDbContext db,
            SiteAccessService access,
            IObjectStorageService storage,
            CancellationToken ct) =>
        {
            if (!await access.CanAccessSiteAsync(siteId, ct))
                return Results.NotFound();

            var doc = await db.SiteDocuments.AsNoTracking()
                .FirstOrDefaultAsync(d =>
                    d.SiteId == siteId &&
                    d.Id == documentId &&
                    d.UploadStatus == DocumentUploadStatus.Uploaded, ct);

            if (doc is null) return Results.NotFound();

            var url = await storage.CreateDownloadUrlAsync(doc.ObjectKey, doc.FileName, TimeSpan.FromMinutes(5), ct);

            using var getRequest = new HttpRequestMessage(HttpMethod.Get, url);
            HttpResponseMessage getResponse;
            try
            {
                getResponse = await StorageUploadClient.SendAsync(
                    getRequest, HttpCompletionOption.ResponseHeadersRead, ct);
            }
            catch (HttpRequestException ex)
            {
                return Results.Problem(
                    title: "Storage unreachable",
                    detail: $"Could not retrieve file from object storage: {ex.Message}",
                    statusCode: StatusCodes.Status502BadGateway);
            }

            if (!getResponse.IsSuccessStatusCode)
            {
                var statusCode = (int)getResponse.StatusCode;
                var reason = getResponse.ReasonPhrase;
                getResponse.Dispose();
                return Results.Problem(
                    title: "Storage download failed",
                    detail: $"Object storage returned {statusCode} {reason}.",
                    statusCode: statusCode == StatusCodes.Status404NotFound
                        ? StatusCodes.Status404NotFound
                        : StatusCodes.Status502BadGateway);
            }

            httpContext.Response.RegisterForDispose(getResponse);

            if (getResponse.Content.Headers.ContentLength is long contentLength)
                httpContext.Response.ContentLength = contentLength;

            var disposition = new ContentDispositionHeaderValue(inline == false ? "attachment" : "inline")
            {
                FileName = doc.FileName
            };
            httpContext.Response.Headers.ContentDisposition = disposition.ToString();

            var contentType = string.IsNullOrWhiteSpace(doc.ContentType)
                ? "application/octet-stream"
                : doc.ContentType;

            var stream = await getResponse.Content.ReadAsStreamAsync(ct);
            return Results.Stream(stream, contentType);
        });

        return app;
    }
}