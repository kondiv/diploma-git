using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using DiplomaGit.Application.Documents;
using ErrorOr;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DiplomaGit.Infrastructure.Storage;

public sealed partial class S3DocumentFileStorage(
    IAmazonS3 s3Client,
    IOptions<S3StorageOptions> options,
    ILogger<S3DocumentFileStorage> logger) : IDocumentFileStorage, IDisposable
{
    private const string DocxContentType =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private readonly S3StorageOptions _options = options.Value;
    private readonly SemaphoreSlim _bucketInitializationLock = new(1, 1);
    private bool _bucketInitialized;

    public async Task<ErrorOr<Success>> UploadAsync(
        string key,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await EnsureBucketAsync(cancellationToken);
            await using var contentStream = new MemoryStream(content, writable: false);
            await s3Client.PutObjectAsync(
                new PutObjectRequest
                {
                    BucketName = _options.DocumentBucket,
                    Key = key,
                    InputStream = contentStream,
                    ContentType = DocxContentType,
                    AutoCloseStream = false
                },
                cancellationToken);

            return Result.Success;
        }
        catch (AmazonS3Exception exception)
        {
            LogUploadFailed(logger, key, exception);
            return DocumentErrors.ContentStorageUnavailable;
        }
    }

    public async Task<ErrorOr<StoredDocumentFile>> DownloadAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await s3Client.GetObjectAsync(
                _options.DocumentBucket,
                key,
                cancellationToken);
            await using var output = new MemoryStream();
            await response.ResponseStream.CopyToAsync(output, cancellationToken);

            return new StoredDocumentFile(
                output.ToArray(),
                string.IsNullOrWhiteSpace(response.Headers.ContentType)
                    ? DocxContentType
                    : response.Headers.ContentType);
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            LogObjectNotFound(logger, key, exception);
            return DocumentErrors.InvalidStoredContent;
        }
        catch (AmazonS3Exception exception)
        {
            LogDownloadFailed(logger, key, exception);
            return DocumentErrors.ContentStorageUnavailable;
        }
    }

    public async Task<ErrorOr<Success>> DeleteAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await s3Client.DeleteObjectAsync(_options.DocumentBucket, key, cancellationToken);
            return Result.Success;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return Result.Success;
        }
        catch (AmazonS3Exception exception)
        {
            LogDeleteFailed(logger, key, exception);
            return DocumentErrors.ContentStorageUnavailable;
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
                    new GetBucketLocationRequest { BucketName = _options.DocumentBucket },
                    cancellationToken);
            }
            catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
            {
                try
                {
                    await s3Client.PutBucketAsync(
                        new PutBucketRequest { BucketName = _options.DocumentBucket },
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

    [LoggerMessage(2001, LogLevel.Error, "Failed to upload document object {DocumentKey}.")]
    private static partial void LogUploadFailed(
        ILogger logger,
        string documentKey,
        Exception exception);

    [LoggerMessage(2002, LogLevel.Warning, "Document object {DocumentKey} was not found.")]
    private static partial void LogObjectNotFound(
        ILogger logger,
        string documentKey,
        Exception exception);

    [LoggerMessage(2003, LogLevel.Error, "Failed to download document object {DocumentKey}.")]
    private static partial void LogDownloadFailed(
        ILogger logger,
        string documentKey,
        Exception exception);

    [LoggerMessage(2004, LogLevel.Error, "Failed to delete document object {DocumentKey}.")]
    private static partial void LogDeleteFailed(
        ILogger logger,
        string documentKey,
        Exception exception);
}
