using Amazon.SQS;
using Amazon.SQS.Model;
using ExpenseManager.Shared.Logging;
using ExpenseManager.Shared.TraceContext;
using OpenTelemetry.Trace;
using System.Diagnostics;
using System.Text.Json;

namespace ExpenseManager.SubmissionApi.Services;

public class SqsPublisher
{
    private readonly IAmazonSQS _sqsClient;
    private readonly ActivitySource _activitySource;
    private readonly string _queueUrl;
    private readonly ILogger<SqsPublisher> _logger;

    public SqsPublisher(
        IAmazonSQS sqsClient,
        ActivitySource activitySource,
        IConfiguration configuration,
        ILogger<SqsPublisher> logger)
    {
        _sqsClient = sqsClient;
        _activitySource = activitySource;
        _queueUrl = configuration["SQS_QUEUE_URL"] 
            ?? throw new InvalidOperationException("SQS_QUEUE_URL not configured");
        _logger = logger;
    }

    public async Task PublishOcrRequestAsync<T>(T message, CancellationToken cancellationToken = default) where T : class
    {
        using var activity = _activitySource.StartActivity("SQS.SendMessage", ActivityKind.Producer);
        
        activity?.SetTag("peer.service", "SQS");  // Para Service Graph
        activity?.SetTag("messaging.system", "aws_sqs");
        activity?.SetTag("messaging.operation", "publish");
        activity?.SetTag("messaging.destination", _queueUrl);
        activity?.SetTag("aws.service", "sqs");
        activity?.SetTag("aws.operation", "SendMessage");
        
        try
        {
            var messageBody = JsonSerializer.Serialize(message, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            // Extract trace context for propagation
            var traceContext = TraceContextPropagation.ExtractTraceContext();
            var messageAttributes = new Dictionary<string, MessageAttributeValue>();

            foreach (var (key, value) in traceContext)
            {
                messageAttributes[key] = new MessageAttributeValue
                {
                    DataType = "String",
                    StringValue = value
                };

                activity?.SetTag($"messaging.header.{key}", value);
            }

            //Add message metadata
           messageAttributes["message_type"] = new MessageAttributeValue
           {
               DataType = "String",
               StringValue = typeof(T).Name
           };

            messageAttributes["timestamp"] = new MessageAttributeValue
            {
                DataType = "String",
                StringValue = DateTime.UtcNow.ToString("O")
            };

            activity?.SetTag("messaging.message_payload_size", messageBody.Length);
            
            activity?.AddEvent(new ActivityEvent("SQS.MessageSending", 
                tags: new ActivityTagsCollection(new[]
                {
                    new KeyValuePair<string, object?>("queue", _queueUrl),
                    new KeyValuePair<string, object?>("message_type", typeof(T).Name),
                    new KeyValuePair<string, object?>("payload_size", messageBody.Length)
                })));

            var request = new SendMessageRequest
            {
                QueueUrl = _queueUrl,
                MessageBody = messageBody,
                MessageAttributes = messageAttributes
            };

            var response = await _sqsClient.SendMessageAsync(request, cancellationToken);
            
            activity?.SetTag("messaging.message_id", response.MessageId);
            activity?.SetTag("aws.request_id", response.ResponseMetadata.RequestId);
            activity?.SetTag("http.status_code", (int)response.HttpStatusCode);
            
            activity?.AddEvent(new ActivityEvent("SQS.MessageSent", 
                tags: new ActivityTagsCollection(new[]
                {
                    new KeyValuePair<string, object?>("message_id", response.MessageId)
                })));
            
            _logger.LogSqsMessagePublished(response.MessageId, _queueUrl, typeof(T).Name);
        }
        catch (AmazonSQSException ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddException(ex);
            
            _logger.LogSqsPublishFailed(_queueUrl, ex.ErrorCode, ex);
            
            throw;
        }
    }
}

