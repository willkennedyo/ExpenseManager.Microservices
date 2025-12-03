using System.Diagnostics;
using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Logging;
using ExpenseManager.Shared.Metrics;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.Shared.TraceContext;
using OpenTelemetry;

namespace ExpenseManager.ValidationWorker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly RabbitMqConsumer<ExpenseSubmitted> _consumer;
    private readonly RabbitMqPublisher _publisher;
    private readonly ActivitySource _activitySource;
    private readonly ExpenseMetrics _metrics;

    public Worker(
        ILogger<Worker> logger,
        RabbitMqConsumer<ExpenseSubmitted> consumer,
        RabbitMqPublisher publisher,
        ActivitySource activitySource,
        ExpenseMetrics metrics)
    {
        _logger = logger;
        _consumer = consumer;
        _publisher = publisher;
        _activitySource = activitySource;
        _metrics = metrics;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogWorkerStarted("ValidationWorker");

        await _consumer.StartConsumingAsync(async (expense) =>
        {
            var startTime = DateTime.UtcNow;
            TraceContextPropagation.InjectTraceContext(expense.TraceContext);

            using var activity = _activitySource.StartActivity("ValidateExpense", ActivityKind.Consumer);
            activity?.SetTag("expense.id", expense.ExpenseId.ToString());
            activity?.SetTag("expense.amount", expense.Amount);
            activity?.SetTag("expense.category", expense.Category);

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

            _logger.LogWorkerProcessingStarted(expense.ExpenseId, "ValidationWorker");

            var validationErrors = new List<string>();

            using (var validateCategoryActivity = _activitySource.StartActivity("ValidateCategory"))
            {
                var validCategories = new[] { "Food", "Transport", "Office", "Other" };
                if (!validCategories.Contains(expense.Category))
                {
                    validationErrors.Add($"Categoria inválida: {expense.Category}. Válidas: {string.Join(", ", validCategories)}");
                }
            }

            using (var validateAmountActivity = _activitySource.StartActivity("ValidateAmount"))
            {
                if (expense.Amount < 1 || expense.Amount > 10000)
                {
                    validationErrors.Add($"Valor deve estar entre 1 e 10000. Valor atual: {expense.Amount}");
                }
            }

            var isValid = !validationErrors.Any();
            activity?.SetTag("validation.result", isValid);
            activity?.SetTag("validation.errors_count", validationErrors.Count);

            // Métricas
            var durationSeconds = (DateTime.UtcNow - startTime).TotalSeconds;
            _metrics.RecordExpenseValidated(isValid, expense.Category);
            _metrics.RecordValidationDuration(durationSeconds, isValid);

            var validatedEvent = new ExpenseValidated
            {
                ExpenseId = expense.ExpenseId,
                IsValid = isValid,
                ValidationErrors = validationErrors,
                ValidatedAt = DateTime.UtcNow,
                TraceContext = TraceContextPropagation.ExtractTraceContext()
            };

            await _publisher.PublishAsync("expense.events", "expense.validated", validatedEvent);

            // Log estruturado
            _logger.LogExpenseValidated(expense.ExpenseId, isValid, validationErrors.Count);
            
            if (!isValid)
            {
                _logger.LogExpenseValidationErrors(expense.ExpenseId, string.Join("; ", validationErrors));
            }

            await Task.CompletedTask;
        });

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(1000, stoppingToken);
        }
    }
}

