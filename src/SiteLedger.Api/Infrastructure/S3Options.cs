// Infrastructure/S3Options.cs
namespace SiteLedger.Api.Infrastructure;

public sealed class S3Options
{
    public const string SectionName = "S3";
    public required string Endpoint { get; init; }
    public string Region { get; init; } = "us-east-1";
    public required string BucketName { get; init; }
    public required string AccessKey { get; init; }
    public required string SecretKey { get; init; }
}