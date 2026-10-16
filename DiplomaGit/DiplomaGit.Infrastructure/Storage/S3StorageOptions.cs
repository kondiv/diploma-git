namespace DiplomaGit.Infrastructure.Storage;

public sealed class S3StorageOptions
{
    public const string SectionName = "S3";

    public string ServiceUrl { get; init; } = string.Empty;

    public string Region { get; init; } = "us-east-1";

    public string AccessKey { get; init; } = string.Empty;

    public string SecretKey { get; init; } = string.Empty;

    public string AvatarBucket { get; init; } = "diplomagit-avatars";

    public string DocumentBucket { get; init; } = "diplomagit-documents";

    public bool ForcePathStyle { get; init; } = true;

    public bool CreateBucketIfMissing { get; init; }
}
