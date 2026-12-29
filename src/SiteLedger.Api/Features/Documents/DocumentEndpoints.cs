using System.Text.RegularExpressions;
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

    [GeneratedRegex(@"[^a-zA-Z0-9._-]+")]
    private static partial Regex UnsafeFileNameChars();

    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sites/{siteId:guid}/documents")
            .WithTags("Site Documents")
            .RequireAuthorization();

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
            if (doc.Category == DocumentCategory.Drawing && doc.DrawingCode is not null)
            {
                var priorDrawings = await db.SiteDocuments
                    .Where(d =>
                        d.SiteId == siteId &&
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
            bool currentDrawingsOnly,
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

            if (currentDrawingsOnly)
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

        return app;
    }
}