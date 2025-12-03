using System.Diagnostics;
using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Logging;
using ExpenseManager.Shared.Metrics;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.Shared.TraceContext;
using ExpenseManager.PostApprovalWorker.Data;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry;

namespace ExpenseManager.PostApprovalWorker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly RabbitMqConsumer<ExpenseApproved> _consumer;
    private readonly RabbitMqPublisher _publisher;
    private readonly IServiceProvider _serviceProvider;
    private readonly ActivitySource _activitySource;
    private readonly ExpenseMetrics _metrics;

    public Worker(
        ILogger<Worker> logger,
        RabbitMqConsumer<ExpenseApproved> consumer,
        RabbitMqPublisher publisher,
        IServiceProvider serviceProvider,
        ActivitySource activitySource,
        ExpenseMetrics metrics)
    {
        _logger = logger;
        _consumer = consumer;
        _publisher = publisher;
        _serviceProvider = serviceProvider;
        _activitySource = activitySource;
        _metrics = metrics;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogWorkerStarted("PostApprovalWorker");

        await _consumer.StartConsumingAsync(async (approval) =>
        {
            if (!approval.IsApproved)
            {
                _logger.LogWorkerReceivedData(approval.ExpenseId, "RejectedApproval", "Skipping post-approval processing");
                return;
            }

            TraceContextPropagation.InjectTraceContext(approval.TraceContext);

            using var activity = _activitySource.StartActivity("ProcessApproval", ActivityKind.Consumer);
            activity?.SetTag("expense.id", approval.ExpenseId.ToString());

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

            _logger.LogPostApprovalStarted(approval.ExpenseId);

            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ExpenseDbContext>();
            
            Models.Expense? expense = null;

            using (var updateActivity = _activitySource.StartActivity("UpdateExpenseStatus"))
            {
                expense = await dbContext.Expenses.FindAsync(approval.ExpenseId);
                if (expense != null)
                {
                    expense.Status = "Approved";
                    expense.ApprovedAt = approval.ApprovedAt;
                    expense.FinalizedAt = DateTime.UtcNow;
                    await dbContext.SaveChangesAsync();
                    
                    updateActivity?.SetTag("expense.status", expense.Status);
                }
            }

            using (var auditActivity = _activitySource.StartActivity("RegisterAudit"))
            {
                await Task.Delay(50);
                _logger.LogWorkerReceivedData(approval.ExpenseId, "AuditLog", $"Approved at {approval.ApprovedAt}");
            }
            if (expense != null)
            {
                var finalizedEvent = new ExpenseFinalized
                {
                    ExpenseId = approval.ExpenseId,
                    Amount = expense.Amount,
                    UserId = expense.UserId,
                    FinalizedAt = expense.FinalizedAt ?? DateTime.UtcNow,
                    TraceContext = TraceContextPropagation.ExtractTraceContext()
                };

                await _publisher.PublishAsync("expense.events", "expense.finalized", finalizedEvent);

                _logger.LogPostApprovalCompleted(approval.ExpenseId, "Approved");
                _logger.LogPostApprovalCompleted(approval.ExpenseId, "Approved");
            }
        });

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(1000, stoppingToken);
        }
    }
}

