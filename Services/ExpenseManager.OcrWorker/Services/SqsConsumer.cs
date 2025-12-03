using Amazon.SQS;
using Amazon.SQS.Model;
using ExpenseManager.Shared.Logging;
using System.Diagnostics;
using System.Text.Json;

namespace ExpenseManager.OcrWorker.Services;

public class SqsConsumer(
    IAmazonSQS sqsClient,
    IConfiguration configuration,
    ILogger<SqsConsumer> logger,
    ActivitySource activitySource)
{
    private readonly ActivitySource _activitySource = activitySource;
    private readonly IAmazonSQS _sqsClient = sqsClient;
    private readonly string _queueUrl = configuration["SQS_QUEUE_URL"]
            ?? throw new InvalidOperationException("SQS_QUEUE_URL not configured");
    private readonly int _maxMessages = int.Parse(configuration["AWS_SQS_MAX_MESSAGES"] ?? "10");
    private readonly int _waitTimeSeconds = int.Parse(configuration["AWS_SQS_WAIT_TIME_SECONDS"] ?? "10");
    private readonly ILogger<SqsConsumer> _logger = logger;

    public async Task<List<Message>> ReceiveMessagesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var activity = _activitySource.StartActivity("SQS.Consume", ActivityKind.Consumer);

            activity?.SetTag("peer.service", "SQS");  // Para Service Graph
            activity?.SetTag("aws.service", "sqs");
            activity?.SetTag("aws.operation", "ReceiveMessage");
            activity?.SetTag("aws.queue", _queueUrl);
            activity?.SetTag("aws.region", _sqsClient.Config.RegionEndpoint?.SystemName ?? "us-east-1");

            var request = new ReceiveMessageRequest
            {
                QueueUrl = _queueUrl,
                MaxNumberOfMessages = _maxMessages,
                WaitTimeSeconds = _waitTimeSeconds,
                MessageAttributeNames = ["All"],
                MessageSystemAttributeNames = [MessageSystemAttributeName.All],
            };

            var response = await _sqsClient.ReceiveMessageAsync(request, cancellationToken);
            
            if (response?.Messages != null && response?.Messages?.Count != 0)
            {
                _logger.LogSqsMessagesReceived(response!.Messages.Count, _queueUrl);

                return response.Messages;
            }
            return [];

        }
        catch (Exception ex)
        {
            _logger.LogSqsReceiveFailed(_queueUrl, ex);
            return [];
        }
    }

    public async Task DeleteMessageAsync(Message message, CancellationToken cancellationToken = default)
    {
        try
        {
            using var activity = _activitySource.StartActivity("SQS.Delete", ActivityKind.Client);

            activity?.SetTag("peer.service", "SQS");  // Para Service Graph
            activity?.SetTag("aws.service", "sqs");
            activity?.SetTag("aws.operation", "DeleteMessage");
            activity?.SetTag("aws.queue", _queueUrl);
            activity?.SetTag("aws.region", _sqsClient.Config.RegionEndpoint?.SystemName ?? "us-east-1");

            await _sqsClient.DeleteMessageAsync(_queueUrl, message.ReceiptHandle, cancellationToken);
            
            _logger.LogSqsMessageDeleted(message.MessageId, _queueUrl);
        }
        catch (Exception ex)
        {
            _logger.LogSqsDeleteFailed(message.MessageId, _queueUrl, ex);
            throw;
        }
    }

    public Dictionary<string, string> ExtractTraceContext(Message message)
    {
        var traceContext = new Dictionary<string, string>();

        _logger.LogSqsTraceContextDebug(message.MessageAttributes.Count);

        foreach (var attr in message.MessageAttributes)
        {
            _logger.LogSqsMessageAttributeExtracted(attr.Key, attr.Value.DataType, attr.Value.StringValue);

            // Accept exact matches and case-insensitive matches
            if (attr.Key.Equals("traceparent", StringComparison.OrdinalIgnoreCase) || 
                attr.Key.Equals("tracestate", StringComparison.OrdinalIgnoreCase))
            {
                traceContext[attr.Key.ToLower()] = attr.Value.StringValue;
                _logger.LogSqsTraceContextExtracted(attr.Key, attr.Value.StringValue);
            }
        }

        if (traceContext.Count == 0)
        {
            _logger.LogSqsNoTraceContext();
        }

        return traceContext;
    }

    /// <summary>
    /// Creates an Activity as a separate trace linked to the producer's trace context from the SQS message.
    /// Uses Activity.AddLink() for asynchronous queue-based communication, which is the
    /// recommended pattern for long-running async operations where parent/child relationships
    /// don't make semantic sense due to temporal disconnection.
    /// </summary>
    public Activity? StartActivityFromMessage(Message message, string activityName)
    {
        var traceContext = ExtractTraceContext(message);
        var traceParent = traceContext.TryGetValue("traceparent", out var tp) ? tp : null;

        if (traceParent != null)
        {
            _logger.LogSqsTraceParentFound(traceParent);
        }
        else
        {
            _logger.LogSqsNoTraceParent(message.MessageId);
            _logger.LogSqsAvailableAttributes(string.Join(", ", message.MessageAttributes.Keys));
        }

        // Parse traceparent to create ActivityLink BEFORE starting the activity
        // Links must be added at Activity creation time, not after
        ActivityLink? link = null;
        ActivityTraceId? producerTraceId = null;
        
        if (traceParent != null)
        {
            try
            {
                // Parse the traceparent to extract TraceId and SpanId
                // W3C Trace Context format: version-traceId-spanId-flags
                // Example: 00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01
                var parts = traceParent.Split('-');
                if (parts.Length >= 3)
                {
                    var traceIdString = parts[1];
                    var spanIdString = parts[2];
                    var flags = parts.Length > 3 ? parts[3] : "00";

                    var traceId = ActivityTraceId.CreateFromString(traceIdString.AsSpan());
                    var spanId = ActivitySpanId.CreateFromString(spanIdString.AsSpan());
                    var traceFlags = flags == "01" ? ActivityTraceFlags.Recorded : ActivityTraceFlags.None;

                    var producerContext = new ActivityContext(traceId, spanId, traceFlags);
                    
                    // Create the link to pass to StartActivity
                    link = new ActivityLink(producerContext);
                    producerTraceId = traceId;

                    _logger.LogSqsPreparingTraceLink(traceId.ToString(), spanId.ToString());
                }
                else
                {
                    _logger.LogSqsInvalidTraceParent(traceParent);
                }
            }
            catch (Exception ex)
            {
                _logger.LogSqsTraceParentParseFailed(traceParent, ex);
            }
        }

        // Create a new, independent activity with the link (if available)
        // This creates a separate trace, which is correct for async queue processing
        var activity = link != null
            ? _activitySource.StartActivity(activityName, ActivityKind.Consumer, parentContext: default, links: new[] { link.Value })
            : _activitySource.StartActivity(activityName, ActivityKind.Consumer);

        if (activity != null && producerTraceId.HasValue)
        {
            _logger.LogSqsTraceLinked(activity.TraceId.ToString(), producerTraceId.Value.ToString());
        }

        // Add SQS-specific tags
        activity?.SetTag("messaging.system", "aws_sqs");
        activity?.SetTag("messaging.operation", "process");
        activity?.SetTag("messaging.message_id", message.MessageId);
        activity?.SetTag("messaging.destination", _queueUrl);
        activity?.SetTag("messaging.source_trace_id", traceParent?.Split('-')[1]);

        return activity;
    }
}

