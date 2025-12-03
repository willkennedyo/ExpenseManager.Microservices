using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DocumentModel;
using ExpenseManager.Shared.Logging;
using ExpenseManager.VerificationWorker.Models;
using System.Diagnostics;

namespace ExpenseManager.VerificationWorker.Services;

public class DynamoDbService
{
    private readonly IAmazonDynamoDB _dynamoDbClient;
    private readonly ActivitySource _activitySource;
    private readonly string _tableName;
    private readonly ILogger<DynamoDbService> _logger;

    public DynamoDbService(
        IAmazonDynamoDB dynamoDbClient,
        ActivitySource activitySource,
        IConfiguration configuration,
        ILogger<DynamoDbService> logger)
    {
        _dynamoDbClient = dynamoDbClient;
        _activitySource = activitySource;
        _tableName = configuration["DYNAMODB_TABLE_NAME"] 
            ?? throw new InvalidOperationException("DYNAMODB_TABLE_NAME not configured");
        _logger = logger;
    }

    public async Task<OcrResult?> GetOcrResultAsync(Guid expenseId, CancellationToken cancellationToken = default)
    {
        using var activity = _activitySource.StartActivity("DynamoDB.GetItem", ActivityKind.Client);
        
        activity?.SetTag("peer.service", "DynamoDB");  // Para Service Graph
        activity?.SetTag("aws.service", "dynamodb");
        activity?.SetTag("aws.operation", "GetItem");
        activity?.SetTag("db.system", "dynamodb");
        activity?.SetTag("db.table", _tableName);
        activity?.SetTag("db.operation", "GetItem");
        activity?.SetTag("db.item_id", expenseId.ToString());

        try
        {
            var table = new TableBuilder(_dynamoDbClient, _tableName)
                .AddHashKey("ExpenseId",DynamoDBEntryType.String)
                .Build();

            var document = await table.GetItemAsync(expenseId.ToString(), cancellationToken);
            
            if (document == null)
            {
                _logger.LogDynamoDbRetrieveNotFound(expenseId);
                return null;
            }

            var result = new OcrResult
            {
                ExpenseId = document["ExpenseId"].AsString(),
                ReceiptKey = document.ContainsKey("ReceiptKey") ? document["ReceiptKey"].AsString() : null,
                TotalAmount = document.ContainsKey("TotalAmount") && document["TotalAmount"].AsString() != "null" 
                    ? decimal.Parse(document["TotalAmount"].AsString()) 
                    : null,
                VendorName = document.ContainsKey("VendorName") ? document["VendorName"].AsString() : null,
                Date = document.ContainsKey("Date") && document["Date"].AsString() != "null" 
                    ? DateTime.Parse(document["Date"].AsString()) 
                    : null,
                Confidence = decimal.Parse(document["Confidence"].AsString()),
                ProcessedAt = DateTime.Parse(document["ProcessedAt"].AsString()),
                RawData = document.ContainsKey("RawData") ? document["RawData"].AsString() : string.Empty
            };

            activity?.SetTag("db.operation.success", true);
            
            _logger.LogDynamoDbRetrieveCompleted(expenseId);

            return result;
        }
        catch (AmazonDynamoDBException ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.SetTag("db.operation.success", false);
            activity?.AddException(ex);
            
            _logger.LogDynamoDbRetrieveFailed(expenseId, ex.ErrorCode, ex);
            
            throw;
        }
    }
}

