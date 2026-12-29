// Infrastructure/S3StorageService.cs
using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using Microsoft.Extensions.Options;

namespace SiteLedger.Api.Infrastructure;

public interface IObjectStorageService
{
    Task<string> CreateUploadUrlAsync(string objectKey, string contentType, TimeSpan ttl, CancellationToken ct);
    Task<string> CreateDownloadUrlAsync(string objectKey, string fileName, TimeSpan ttl, CancellationToken ct);
    Task<long?> GetObjectSizeIfExistsAsync(string objectKey, CancellationToken ct);
}

public sealed class S3StorageService(
    IAmazonS3 s3,
    IOptions<S3Options> options) : IObjectStorageService
{
    private readonly S3Options _opts = options.Value;
    private readonly SemaphoreSlim _bucketLock = new(1, 1);
    private bool _bucketVerified;

    private async Task EnsureBucketAsync(CancellationToken ct)
    {
        if (_bucketVerified) return;

        await _bucketLock.WaitAsync(ct);
        try
        {
            if (_bucketVerified) return;
            var exists = await AmazonS3Util.DoesS3BucketExistV2Async(s3, _opts.BucketName);
            if (!exists)
            {
                await s3.PutBucketAsync(new PutBucketRequest { BucketName = _opts.BucketName }, ct);
            }
            _bucketVerified = true;
        }
        finally
        {
            _bucketLock.Release();
        }
    }

    private Protocol ResolveProtocol() =>
        _opts.Endpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            ? Protocol.HTTP
            : Protocol.HTTPS;

    public async Task<string> CreateUploadUrlAsync(
        string objectKey, string contentType, TimeSpan ttl, CancellationToken ct)
    {
        await EnsureBucketAsync(ct);
        return await s3.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = _opts.BucketName,
            Key = objectKey,
            Verb = HttpVerb.PUT,
            Protocol = ResolveProtocol(),
            ContentType = contentType,
            Expires = DateTime.UtcNow.Add(ttl)
        });
    }

    public async Task<string> CreateDownloadUrlAsync(
        string objectKey, string fileName, TimeSpan ttl, CancellationToken ct)
    {
        await EnsureBucketAsync(ct);
        return await s3.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = _opts.BucketName,
            Key = objectKey,
            Verb = HttpVerb.GET,
            Protocol = ResolveProtocol(),
            Expires = DateTime.UtcNow.Add(ttl),
            ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                ContentDisposition = $"inline; filename=\"{fileName}\""
            }
        });
    }

    public async Task<long?> GetObjectSizeIfExistsAsync(string objectKey, CancellationToken ct)
    {
        try
        {
            var meta = await s3.GetObjectMetadataAsync(
                new GetObjectMetadataRequest { BucketName = _opts.BucketName, Key = objectKey }, ct);
            return meta.ContentLength;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }
}