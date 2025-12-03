using Amazon.S3;
using Amazon.S3.Model;
using ExpenseManager.Shared.Logging;
using OpenTelemetry.Trace;
using System.Diagnostics;

namespace ExpenseManager.SubmissionApi.Services;

public class S3Service
{
    private readonly IAmazonS3 _s3Client;
    private readonly ActivitySource _activitySource;
    private readonly string _bucketName;
    private readonly ILogger<S3Service> _logger;

    public S3Service(
        IAmazonS3 s3Client,
        ActivitySource activitySource,
        IConfiguration configuration,
        ILogger<S3Service> logger)
    {
        _s3Client = s3Client;
        _activitySource = activitySource;
        _bucketName = configuration["S3_BUCKET_NAME"] 
            ?? throw new InvalidOperationException("S3_BUCKET_NAME not configured");
        _logger = logger;
    }

    public async Task<string> UploadReceiptAsync(Guid expenseId, IFormFile file, CancellationToken cancellationToken = default)
    {
        using var activity = _activitySource.StartActivity("S3.PutObject", ActivityKind.Client);
        
        var key = $"receipts/{expenseId}/{DateTime.UtcNow:yyyyMMdd-HHmmss}-{file.FileName}";
        
        activity?.SetTag("peer.service", "S3");  // Para Service Graph
        activity?.SetTag("aws.service", "s3");
        activity?.SetTag("aws.operation", "PutObject");
        activity?.SetTag("aws.bucket", _bucketName);
        activity?.SetTag("aws.key", key);
        activity?.SetTag("aws.region", _s3Client.Config.RegionEndpoint?.SystemName ?? "us-east-1");
        activity?.SetTag("file.size", file.Length);
        activity?.SetTag("file.content_type", file.ContentType);

        try
        {
            using var stream = file.OpenReadStream();
            
            var request = new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = key,
                InputStream = stream,
                ContentType = file.ContentType,
                Metadata =
                {
                    ["expense-id"] = expenseId.ToString(),
                    ["upload-timestamp"] = DateTime.UtcNow.ToString("O")
                }
            };

            activity?.AddEvent(new ActivityEvent("S3.UploadStarted", 
                tags: new ActivityTagsCollection(new[]
                {
                    new KeyValuePair<string, object?>("bucket", _bucketName),
                    new KeyValuePair<string, object?>("key", key),
                    new KeyValuePair<string, object?>("size_bytes", file.Length)
                })));

            var response = await _s3Client.PutObjectAsync(request, cancellationToken);
            
            activity?.SetTag("aws.request_id", response.ResponseMetadata.RequestId);
            activity?.SetTag("http.status_code", (int)response.HttpStatusCode);
            
            activity?.AddEvent(new ActivityEvent("S3.UploadCompleted"));
            
            _logger.LogS3UploadCompleted(expenseId, key, file.Length);

            return key;
        }
        catch (AmazonS3Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddException(ex);
            
            _logger.LogS3UploadFailed(expenseId, ex.ErrorCode, ex);
            
            throw;
        }
    }

    public async Task<(Stream Stream, string ContentType)> DownloadReceiptAsync(
        string s3Key, 
        CancellationToken cancellationToken = default)
    {
        using var activity = _activitySource.StartActivity("S3.GetObject", ActivityKind.Client);
        
        activity?.SetTag("peer.service", "S3");  // Para Service Graph
        activity?.SetTag("aws.service", "s3");
        activity?.SetTag("aws.operation", "GetObject");
        activity?.SetTag("aws.bucket", _bucketName);
        activity?.SetTag("aws.key", s3Key);
        activity?.SetTag("aws.region", _s3Client.Config.RegionEndpoint?.SystemName ?? "us-east-1");

        try
        {
            var request = new GetObjectRequest
            {
                BucketName = _bucketName,
                Key = s3Key
            };

            var response = await _s3Client.GetObjectAsync(request, cancellationToken);
            
            activity?.SetTag("aws.request_id", response.ResponseMetadata.RequestId);
            activity?.SetTag("http.status_code", (int)response.HttpStatusCode);
            activity?.SetTag("content.length", response.ContentLength);
            
            _logger.LogS3DownloadCompleted(s3Key, response.ContentLength);

            return (response.ResponseStream, response.Headers.ContentType);
        }
        catch (AmazonS3Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddException(ex);
            
            _logger.LogS3DownloadFailed(s3Key, ex.ErrorCode, ex);
            
            throw;
        }
    }
}

