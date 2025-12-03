using System.Diagnostics;
using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Logging;
using ExpenseManager.Shared.Metrics;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.Shared.TraceContext;
using ExpenseManager.SubmissionApi.Data;
using ExpenseManager.SubmissionApi.Models;
using ExpenseManager.SubmissionApi.Services;
using Microsoft.AspNetCore.Mvc;
using OpenTelemetry;

namespace ExpenseManager.SubmissionApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ExpensesController : ControllerBase
{
    private readonly ExpenseDbContext _context;
    private readonly RabbitMqPublisher _publisher;
    private readonly ActivitySource _activitySource;
    private readonly ILogger<ExpensesController> _logger;
    private readonly ExpenseMetrics _metrics;
    private readonly S3Service? _s3Service;
    private readonly SqsPublisher? _sqsPublisher;
    private readonly AWSTraceContextPropagator _propagator = new();

    public ExpensesController(
        ExpenseDbContext context,
        RabbitMqPublisher publisher,
        ActivitySource activitySource,
        ILogger<ExpensesController> logger,
        ExpenseMetrics metrics,
        S3Service? s3Service = null,
        SqsPublisher? sqsPublisher = null)
    {
        _context = context;
        _publisher = publisher;
        _activitySource = activitySource;
        _logger = logger;
        _metrics = metrics;
        _s3Service = s3Service;
        _sqsPublisher = sqsPublisher;
    }

    [HttpPost]
    public async Task<IActionResult> SubmitExpense([FromBody] SubmitExpenseRequest request)
    {
        using var activity = _activitySource.StartActivity("SubmitExpense", ActivityKind.Server);
        
        if (string.IsNullOrWhiteSpace(request.UserId) || request.Amount <= 0)
        {
            return BadRequest("UserId e Amount são obrigatórios e Amount deve ser maior que zero");
        }

        var expense = new Expense
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            Amount = request.Amount,
            Category = request.Category,
            Status = "Submitted",
            SubmittedAt = DateTime.UtcNow
        };

        // Adicionar Baggage para propagação de contexto
        Baggage.SetBaggage("user.id", request.UserId);
        Baggage.SetBaggage("expense.id", expense.Id.ToString());
        Baggage.SetBaggage("request.id", Guid.NewGuid().ToString());
        Baggage.SetBaggage("client.type", "api");

        activity?.SetTag("expense.id", expense.Id.ToString());
        activity?.SetTag("expense.amount", expense.Amount);
        activity?.SetTag("expense.category", expense.Category);
        
        // Adicionar Baggage como tags no span para visibilidade
        foreach (var (key, value) in Baggage.Current)
        {
            activity?.SetTag($"baggage.{key}", value);
        }

        _logger.LogWorkerProcessingStarted(expense.Id, "SubmissionApi");

        using (var dbActivity = _activitySource.StartActivity("SaveExpense", ActivityKind.Client))
        {
            _context.Expenses.Add(expense);
            await _context.SaveChangesAsync();
        }

        var expenseSubmittedEvent = new ExpenseSubmitted
        {
            ExpenseId = expense.Id,
            UserId = expense.UserId,
            Amount = expense.Amount,
            Category = expense.Category,
            SubmittedAt = expense.SubmittedAt,
            TraceContext = TraceContextPropagation.ExtractTraceContext()
        };

        using (var publishActivity = _activitySource.StartActivity("PublishExpenseSubmitted", ActivityKind.Producer))
        {
            await _publisher.PublishAsync("expense.events", "expense.submitted", expenseSubmittedEvent);
            
            // Métricas customizadas
            _metrics.RecordExpenseSubmitted(expense.Category, expense.UserId);
            _metrics.RecordExpenseAmount((double)expense.Amount, expense.Category);

            // Log estruturado
            _logger.LogExpenseSubmitted(expense.Id, expense.UserId, expense.Amount, expense.Category);
        }

        return CreatedAtAction(nameof(GetExpense), new { id = expense.Id }, expense);
    }

    [HttpPost("with-receipt")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> SubmitExpenseWithReceipt([FromForm] CreateExpenseRequest request, IFormFile? receipt)
    {
        using var activity = _activitySource.StartActivity("SubmitExpenseWithReceipt", ActivityKind.Server);
        
        // Validar campos básicos
        if (string.IsNullOrWhiteSpace(request.UserId) || request.Amount <= 0)
        {
            return BadRequest("UserId e Amount são obrigatórios e Amount deve ser maior que zero");
        }

        // Validar imagem se fornecida
        string? receiptS3Key = null;
        if (receipt != null)
        {
            if (_s3Service == null || _sqsPublisher == null)
            {
                return StatusCode(503, "AWS services not configured");
            }

            // Validar tipo de arquivo
            var allowedTypes = new[] { "image/jpeg", "image/jpg", "image/png", "application/pdf" };
            if (!allowedTypes.Contains(receipt.ContentType.ToLower()))
            {
                return BadRequest($"Invalid file type. Allowed: {string.Join(", ", allowedTypes)}");
            }

            // Validar tamanho (5MB)
            const long maxFileSize = 5 * 1024 * 1024;
            if (receipt.Length > maxFileSize)
            {
                return BadRequest($"File too large. Maximum size: {maxFileSize / (1024 * 1024)}MB");
            }

            activity?.SetTag("receipt.provided", true);
            activity?.SetTag("receipt.size", receipt.Length);
            activity?.SetTag("receipt.content_type", receipt.ContentType);
        }

        var expense = new Expense
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            Amount = request.Amount,
            Category = request.Category,
            Status = "Submitted",
            SubmittedAt = DateTime.UtcNow,
            OccurredAt = request.OccurredAt ?? DateTime.UtcNow,
            HasReceipt = receipt != null
        };

        // Adicionar Baggage para propagação de contexto
        Baggage.SetBaggage("user.id", request.UserId);
        Baggage.SetBaggage("expense.id", expense.Id.ToString());
        Baggage.SetBaggage("request.id", Guid.NewGuid().ToString());
        Baggage.SetBaggage("client.type", "api");

        activity?.SetTag("expense.id", expense.Id.ToString());
        activity?.SetTag("expense.amount", expense.Amount);
        activity?.SetTag("expense.category", expense.Category);
        activity?.SetTag("expense.has_receipt", expense.HasReceipt);
        
        // Adicionar Baggage como tags no span para visibilidade
        foreach (var (key, value) in Baggage.Current)
        {
            activity?.SetTag($"baggage.{key}", value);
        }

        // Upload para S3 se houver recibo
        if (receipt != null && _s3Service != null)
        {
            receiptS3Key = await _s3Service.UploadReceiptAsync(expense.Id, receipt);
            expense.ReceiptS3Key = receiptS3Key;
            
            _logger.LogWorkerReceivedData(expense.Id, "ReceiptUploaded", $"S3Key={receiptS3Key}, Size={receipt.Length}");
        }

        // Salvar no PostgreSQL
        using (var dbActivity = _activitySource.StartActivity("SaveExpense", ActivityKind.Client))
        {
            _context.Expenses.Add(expense);
            await _context.SaveChangesAsync();
        }

        // Publicar mensagem no SQS para processamento OCR
        if (receipt != null && _sqsPublisher != null && receiptS3Key != null)
        {
            var ocrRequest = new ExpenseOcrRequest
            {
                ExpenseId = expense.Id,
                ReceiptS3Key = receiptS3Key,
                ExpectedAmount = expense.Amount,
                ExpectedDate = expense.OccurredAt ?? DateTime.UtcNow,
                TraceContext = TraceContextPropagation.ExtractTraceContext()
            };

            await _sqsPublisher.PublishOcrRequestAsync(ocrRequest);
            
            _logger.LogWorkerReceivedData(expense.Id, "OcrRequestPublished", $"S3Key={receiptS3Key}");
        }

        // Publicar evento no RabbitMQ
        var expenseSubmittedEvent = new ExpenseSubmitted
        {
            ExpenseId = expense.Id,
            UserId = expense.UserId,
            Amount = expense.Amount,
            Category = expense.Category,
            SubmittedAt = expense.SubmittedAt,
            TraceContext = TraceContextPropagation.ExtractTraceContext()
        };

        using (var publishActivity = _activitySource.StartActivity("PublishExpenseSubmitted", ActivityKind.Producer))
        {
            await _publisher.PublishAsync("expense.events", "expense.submitted", expenseSubmittedEvent);
            
            // Métricas customizadas
            _metrics.RecordExpenseSubmitted(expense.Category, expense.UserId);
            _metrics.RecordExpenseAmount((double)expense.Amount, expense.Category);

            // Log estruturado
            _logger.LogExpenseSubmitted(expense.Id, expense.UserId, expense.Amount, expense.Category);
        }

        return CreatedAtAction(nameof(GetExpense), new { id = expense.Id }, expense);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetExpense(Guid id)
    {
        using var activity = _activitySource.StartActivity("GetExpense", ActivityKind.Server);
        activity?.SetTag("expense.id", id.ToString());

        var expense = await _context.Expenses.FindAsync(id);
        
        if (expense == null)
        {
            return NotFound();
        }

        return Ok(expense);
    }
}

public record SubmitExpenseRequest(string UserId, decimal Amount, string Category);

