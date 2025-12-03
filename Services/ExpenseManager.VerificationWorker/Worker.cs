using ExpenseManager.Shared.Logging;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.Shared.TraceContext;
using ExpenseManager.VerificationWorker.Data;
using ExpenseManager.VerificationWorker.Models;
using ExpenseManager.VerificationWorker.Services;
using OpenTelemetry;
using System.Diagnostics;

namespace ExpenseManager.VerificationWorker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly RabbitMqConsumer<OcrCompleted> _rabbitConsumer;
    private readonly ExpenseDbContext _context;
    private readonly DynamoDbService _dynamoDbService;
    private readonly ActivitySource _activitySource;
    private readonly IServiceScopeFactory _serviceScopeFactory;

    public Worker(
        ILogger<Worker> logger,
        RabbitMqConsumer<OcrCompleted> rabbitConsumer,
        IServiceScopeFactory serviceScopeFactory,
        DynamoDbService dynamoDbService,
        ActivitySource activitySource)
    {
        _logger = logger;
        _rabbitConsumer = rabbitConsumer;
        _serviceScopeFactory = serviceScopeFactory;
        _dynamoDbService = dynamoDbService;
        _activitySource = activitySource;
        
        using var scope = serviceScopeFactory.CreateScope();
        _context = scope.ServiceProvider.GetRequiredService<ExpenseDbContext>();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogWorkerStarted("VerificationWorker");

        await _rabbitConsumer.StartConsumingAsync(async (ocrCompleted) =>
        {
            // Inject trace context from message
            TraceContextPropagation.InjectTraceContext(ocrCompleted.TraceContext);

            using var activity = _activitySource.StartActivity("VerifyExpense", ActivityKind.Consumer);
            activity?.SetTag("expense.id", ocrCompleted.ExpenseId.ToString());
            activity?.SetTag("messaging.system", "rabbitmq");
            activity?.SetTag("messaging.operation", "process");

            // Recuperar Baggage propagado
            var userId = Baggage.GetBaggage("user.id");
            var expenseId = Baggage.GetBaggage("expense.id");
            var requestId = Baggage.GetBaggage("request.id");
            var clientType = Baggage.GetBaggage("client.type");

            // Adicionar Baggage como tags no span
            if (!string.IsNullOrEmpty(userId)) activity?.SetTag("baggage.user.id", userId);
            if (!string.IsNullOrEmpty(expenseId)) activity?.SetTag("baggage.expense.id", expenseId);
            if (!string.IsNullOrEmpty(requestId)) activity?.SetTag("baggage.request.id", requestId);
            if (!string.IsNullOrEmpty(clientType)) activity?.SetTag("baggage.client.type", clientType);

            try
            {
                using var scope = _serviceScopeFactory.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<ExpenseDbContext>();

                _logger.LogVerificationStarted(ocrCompleted.ExpenseId);

                // Buscar despesa original do PostgreSQL
                var expense = await dbContext.Expenses.FindAsync(ocrCompleted.ExpenseId);
                
                if (expense == null)
                {
                    _logger.LogVerificationInfoLog(ocrCompleted.ExpenseId, "Expense not found in database");
                    activity?.SetTag("verification.expense_found", false);
                    return;
                }

                activity?.SetTag("verification.expense_found", true);
                activity?.SetTag("expense.original_amount", expense.Amount);
                activity?.SetTag("expense.occurred_at", expense.OccurredAt?.ToString("o") ?? "null");

                // Buscar resultado OCR do DynamoDB
                var ocrResult = await _dynamoDbService.GetOcrResultAsync(ocrCompleted.ExpenseId);
                
                if (ocrResult == null)
                {
                    _logger.LogVerificationInfoLog(ocrCompleted.ExpenseId, "OCR result not found in DynamoDB");
                    activity?.SetTag("verification.ocr_found", false);
                    
                    expense.IsVerified = false;
                    expense.VerificationNotes = "OCR result not found in DynamoDB";
                    expense.VerifiedAt = DateTime.UtcNow;
                    
                    await dbContext.SaveChangesAsync();
                    return;
                }

                activity?.SetTag("verification.ocr_found", true);
                activity?.SetTag("ocr.extracted_amount", ocrResult.TotalAmount ?? 0m);
                activity?.SetTag("ocr.extracted_date", ocrResult.Date?.ToString("o") ?? "null");
                activity?.SetTag("ocr.confidence", (double)ocrResult.Confidence);

                // Comparar dados
                var verification = CompareData(expense, ocrResult);
                
                activity?.SetTag("verification.is_match", verification.IsMatch);
                activity?.SetTag("verification.confidence", (double)verification.Confidence);

                // Atualizar PostgreSQL
                expense.IsVerified = verification.IsMatch;
                expense.VerificationNotes = verification.Notes;
                expense.VerifiedAt = DateTime.UtcNow;
                
                await dbContext.SaveChangesAsync();
                
                _logger.LogVerificationCompleted(expense.Id, verification.IsMatch, verification.Notes ?? "No notes");
            }
            catch (Exception ex)
            {
                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                activity?.AddException(ex);
                
                _logger.LogError(ex,
                    "Failed to verify expense: ExpenseId={ExpenseId}",
                    ocrCompleted.ExpenseId);
            }
        });

        // Keep the worker running
        await Task.Delay(Timeout.Infinite, stoppingToken);
        
        _logger.LogInformation("Verification Worker stopped at: {time}", DateTimeOffset.Now);
    }

    private VerificationResult CompareData(Expense expense, OcrResult ocr)
    {
        var tolerance = 0.05m; // 5% de tolerância
        var dateTolerance = TimeSpan.FromDays(1);
        
        var notes = new List<string>();
        var amountMatch = false;
        var dateMatch = true;

        // Comparar valor
        if (ocr.TotalAmount.HasValue)
        {
            var difference = Math.Abs(expense.Amount - ocr.TotalAmount.Value);
            var percentDiff = difference / expense.Amount;
            amountMatch = percentDiff <= tolerance;
            
            if (!amountMatch)
            {
                notes.Add($"Amount mismatch: Expected {expense.Amount:C}, OCR {ocr.TotalAmount:C} (diff: {percentDiff:P})");
                _logger.LogVerificationMismatchDetected(expense.Id, expense.Amount, ocr.TotalAmount.Value, difference);
            }
        }
        else
        {
            notes.Add("Amount not extracted from receipt");
        }

        // Comparar data
        if (expense.OccurredAt.HasValue && ocr.Date.HasValue)
        {
            var dateDiff = Math.Abs((expense.OccurredAt.Value - ocr.Date.Value).TotalDays);
            dateMatch = dateDiff <= dateTolerance.TotalDays;
            
            if (!dateMatch)
            {
                notes.Add($"Date mismatch: Expected {expense.OccurredAt:d}, OCR {ocr.Date:d} (diff: {dateDiff:F0} days)");
            }
        }
        else if (expense.OccurredAt.HasValue && !ocr.Date.HasValue)
        {
            notes.Add("Date not extracted from receipt");
        }

        // Adicionar informações do vendor
        if (!string.IsNullOrEmpty(ocr.VendorName))
        {
            notes.Add($"Vendor: {ocr.VendorName}");
        }

        var isMatch = amountMatch && (dateMatch || !expense.OccurredAt.HasValue);
        
        if (isMatch)
        {
            notes.Clear();
            notes.Add($"Verified successfully (Confidence: {ocr.Confidence:F2}%)");
            if (!string.IsNullOrEmpty(ocr.VendorName))
            {
                notes.Add($"Vendor: {ocr.VendorName}");
            }
        }

        return new VerificationResult
        {
            IsMatch = isMatch,
            Notes = string.Join("; ", notes),
            Confidence = ocr.Confidence
        };
    }
}

