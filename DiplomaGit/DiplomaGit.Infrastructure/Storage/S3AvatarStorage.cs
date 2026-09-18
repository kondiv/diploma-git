using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using DiplomaGit.Application.Users.Errors;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Models;
using ErrorOr;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DiplomaGit.Infrastructure.Storage;

public sealed partial class S3AvatarStorage(
    IAmazonS3 s3Client,
    IOptions<S3StorageOptions> options,
    ILogger<S3AvatarStorage> logger) : IAvatarStorage, IDisposable
{
    private readonly S3StorageOptions _options = options.Value;
    private readonly SemaphoreSlim _bucketInitializationLock = new(1, 1);
    private bool _bucketInitialized;

    public async Task<ErrorOr<Success>> UploadAsync(
        string key,
        byte[] content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await EnsureBucketAsync(cancellationToken);
            await using var contentStream = new MemoryStream(content, writable: false);

            await s3Client.PutObjectAsync(
                new PutObjectRequest
                {
                    BucketName = _options.AvatarBucket,
                    Key = key,
                    InputStream = contentStream,
                    ContentType = contentType,
                    AutoCloseStream = false
                },
                cancellationToken);

            return Result.Success;
        }
        catch (AmazonS3Exception exception)
        {
            LogUploadFailed(logger, key, exception);
            return UserErrors.AvatarStorageUnavailable;
        }
    }

    public async Task<ErrorOr<AvatarFile>> DownloadAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await s3Client.GetObjectAsync(
                _options.AvatarBucket,
                key,
                cancellationToken);
            await using var output = new MemoryStream();
            await response.ResponseStream.CopyToAsync(output, cancellationToken);

            return new AvatarFile(
                output.ToArray(),
                response.Headers.ContentType,
                response.ETag ?? string.Empty);
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            LogObjectNotFound(logger, key, exception);
            return UserErrors.AvatarStorageUnavailable;
        }
        catch (AmazonS3Exception exception)
        {
            LogDownloadFailed(logger, key, exception);
            return UserErrors.AvatarStorageUnavailable;
        }
    }

    public async Task<ErrorOr<Success>> DeleteAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await s3Client.DeleteObjectAsync(_options.AvatarBucket, key, cancellationToken);
            return Result.Success;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return Result.Success;
        }
        catch (AmazonS3Exception exception)
        {
            LogDeleteFailed(logger, key, exception);
            return UserErrors.AvatarStorageUnavailable;
        }
    }

    private async Task EnsureBucketAsync(CancellationToken cancellationToken)
    {
        if (_bucketInitialized || !_options.CreateBucketIfMissing)
            return;

        await _bucketInitializationLock.WaitAsync(cancellationToken);
        try
        {
            if (_bucketInitialized)
                return;

            try
            {
                await s3Client.GetBucketLocationAsync(
                    new GetBucketLocationRequest { BucketName = _options.AvatarBucket },
                    cancellationToken);
            }
            catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
            {
                try
                {
                    await s3Client.PutBucketAsync(
                        new PutBucketRequest { BucketName = _options.AvatarBucket },
                        cancellationToken);
                }
                catch (AmazonS3Exception creationException)
                    when (creationException.StatusCode == HttpStatusCode.Conflict)
                {
                    // Another application instance created the bucket concurrently.
                }
            }

            _bucketInitialized = true;
        }
        finally
        {
            _bucketInitializationLock.Release();
        }
    }

    public void Dispose() => _bucketInitializationLock.Dispose();

    [LoggerMessage(1001, LogLevel.Error, "Failed to upload avatar object {AvatarKey}.")]
    private static partial void LogUploadFailed(
        ILogger logger,
        string avatarKey,
        Exception exception);

    [LoggerMessage(1002, LogLevel.Warning, "Avatar object {AvatarKey} was not found.")]
    private static partial void LogObjectNotFound(
        ILogger logger,
        string avatarKey,
        Exception exception);

    [LoggerMessage(1003, LogLevel.Error, "Failed to download avatar object {AvatarKey}.")]
    private static partial void LogDownloadFailed(
        ILogger logger,
        string avatarKey,
        Exception exception);

    [LoggerMessage(1004, LogLevel.Error, "Failed to delete avatar object {AvatarKey}.")]
    private static partial void LogDeleteFailed(
        ILogger logger,
        string avatarKey,
        Exception exception);
}
