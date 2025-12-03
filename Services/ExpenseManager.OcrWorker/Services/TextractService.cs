using Amazon.Textract;
using Amazon.Textract.Model;
using ExpenseManager.OcrWorker.Models;
using ExpenseManager.Shared.Logging;
using System.Diagnostics;
using System.Text.Json;

namespace ExpenseManager.OcrWorker.Services;

public class TextractService(
    IAmazonTextract textractClient,
    ActivitySource activitySource,
    IConfiguration configuration,
    ILogger<TextractService> logger)
{
    private readonly IAmazonTextract _textractClient = textractClient;
    private readonly ActivitySource _activitySource = activitySource;
    private readonly string _bucketName = configuration["S3_BUCKET_NAME"]
            ?? throw new InvalidOperationException("S3_BUCKET_NAME not configured");
    private readonly ILogger<TextractService> _logger = logger;

    public async Task<OcrResult> AnalyzeExpenseAsync(
        Guid expenseId, 
        string s3Key, 
        CancellationToken cancellationToken = default)
    {
        using var activity = _activitySource.StartActivity("Textract.AnalyzeExpense", ActivityKind.Client);
        
        activity?.SetTag("aws.service", "textract");
        activity?.SetTag("aws.operation", "AnalyzeExpense");
        activity?.SetTag("aws.s3.bucket", _bucketName);
        activity?.SetTag("aws.s3.key", s3Key);
        activity?.SetTag("expense.id", expenseId.ToString());

        try
        {
            var request = new AnalyzeExpenseRequest
            {
                Document = new Document
                {
                    S3Object = new Amazon.Textract.Model.S3Object
                    {
                        Bucket = _bucketName,
                        Name = s3Key
                    }
                }
            };

            activity?.AddEvent(new ActivityEvent("Textract.AnalysisStarted", 
                tags: [.. new[]
                {
                    new KeyValuePair<string, object?>("bucket", _bucketName),
                    new KeyValuePair<string, object?>("key", s3Key),
                    new KeyValuePair<string, object?>("expense_id", expenseId.ToString())
                }]));

            var response = await _textractClient.AnalyzeExpenseAsync(request, cancellationToken);
            
            activity?.SetTag("textract.documents_count", response.ExpenseDocuments.Count);

            var result = new OcrResult
            {
                ExpenseId = expenseId.ToString(),
                ReceiptKey = s3Key,
                ProcessedAt = DateTime.UtcNow,
                Confidence = 0
            };

            var totalFieldsExtracted = 0;
            var confidenceSum = 0.0;
            var confidenceCount = 0;

            // Processar documentos de despesa retornados pelo Textract
            foreach (var doc in response.ExpenseDocuments)
            {
                totalFieldsExtracted += doc.SummaryFields.Count;

                foreach (var field in doc.SummaryFields)
                {
                    var fieldType = field.Type?.Text;
                    var value = field.ValueDetection?.Text;
                    var confidence = field.ValueDetection?.Confidence ?? 0;

                    if (confidence > 0)
                    {
                        confidenceSum += confidence;
                        confidenceCount++;
                    }

                    switch (fieldType)
                    {
                        case "TOTAL":
                            if (!string.IsNullOrEmpty(value) && 
                                decimal.TryParse(value.Replace("$", "").Replace(".", "").Replace(",", ".").Trim(), 
                                    out var amount))
                            {
                                result.TotalAmount = amount;
                            }
                            break;
                        case "VENDOR_NAME":
                            result.VendorName = value;
                            break;
                        case "INVOICE_RECEIPT_DATE":
                            if (!string.IsNullOrEmpty(value) && 
                                DateTime.TryParse(value, out var date))
                            {
                                result.Date = date;
                            }
                            break;
                    }
                }
            }

            // Calcular confiança média
            result.Confidence = confidenceCount > 0 
                ? (decimal)(confidenceSum / confidenceCount) 
                : 0m;

            // Armazenar dados brutos para auditoria
            result.RawData = JsonSerializer.Serialize(response.ExpenseDocuments, new JsonSerializerOptions
            {
                WriteIndented = false
            });

            activity?.SetTag("textract.fields_extracted", totalFieldsExtracted);
            activity?.SetTag("textract.confidence", (double)result.Confidence);
            activity?.SetTag("textract.has_total", result.TotalAmount.HasValue);
            activity?.SetTag("textract.has_vendor", !string.IsNullOrEmpty(result.VendorName));
            activity?.SetTag("textract.has_date", result.Date.HasValue);

            activity?.AddEvent(new ActivityEvent("Textract.AnalysisCompleted", 
                tags: new ActivityTagsCollection(
                [
                    new KeyValuePair<string, object?>("fields_count", totalFieldsExtracted),
                    new KeyValuePair<string, object?>("total_amount", result.TotalAmount ?? 0m),
                    new KeyValuePair<string, object?>("vendor_name", result.VendorName ?? "not_found"),
                    new KeyValuePair<string, object?>("confidence", (double)result.Confidence)
                ])));

            _logger.LogTextractAnalysisCompleted(expenseId, result.TotalAmount ?? 0m, (double)result.Confidence, totalFieldsExtracted);

            return result;
        }
        catch (AmazonTextractException ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddException(ex);
            
            _logger.LogTextractAnalysisFailed(expenseId, ex.ErrorCode, ex);
            
            throw;
        }
    }
}

