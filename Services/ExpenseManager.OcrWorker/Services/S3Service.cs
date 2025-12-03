using Amazon.S3;
using Amazon.S3.Model;
using ExpenseManager.Shared.Logging;
using System.Diagnostics;

namespace ExpenseManager.OcrWorker.Services;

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

    public async Task<byte[]> DownloadAsync(string s3Key, CancellationToken cancellationToken = default)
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

            activity?.AddEvent(new ActivityEvent("S3.DownloadStarted", 
                tags: new ActivityTagsCollection(new[]
                {
                    new KeyValuePair<string, object?>("bucket", _bucketName),
                    new KeyValuePair<string, object?>("key", s3Key)
                })));

            using var response = await _s3Client.GetObjectAsync(request, cancellationToken);
            
            using var memoryStream = new MemoryStream();
            await response.ResponseStream.CopyToAsync(memoryStream, cancellationToken);
            var bytes = memoryStream.ToArray();
            
            activity?.SetTag("aws.request_id", response.ResponseMetadata.RequestId);
            activity?.SetTag("http.status_code", (int)response.HttpStatusCode);
            activity?.SetTag("content.length", bytes.Length);
            
            activity?.AddEvent(new ActivityEvent("S3.DownloadCompleted", 
                tags: new ActivityTagsCollection(new[]
                {
                    new KeyValuePair<string, object?>("size_bytes", bytes.Length)
                })));
            
            _logger.LogS3DownloadCompleted(s3Key, bytes.Length);

            return bytes;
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

