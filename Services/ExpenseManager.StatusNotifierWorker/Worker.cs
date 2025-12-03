using System.Diagnostics;
using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Logging;
using ExpenseManager.Shared.Metrics;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.Shared.TraceContext;
using OpenTelemetry;

namespace ExpenseManager.StatusNotifierWorker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly RabbitMqConsumer<ExpenseSubmitted> _submittedConsumer;
    private readonly RabbitMqConsumer<ExpenseApproved> _approvedConsumer;
    private readonly ActivitySource _activitySource;
    private readonly ExpenseMetrics _metrics;

    public Worker(
        ILogger<Worker> logger,
        RabbitMqConsumer<ExpenseSubmitted> submittedConsumer,
        RabbitMqConsumer<ExpenseApproved> approvedConsumer,
        ActivitySource activitySource,
        ExpenseMetrics metrics)
    {
        _logger = logger;
        _submittedConsumer = submittedConsumer;
        _approvedConsumer = approvedConsumer;
        _activitySource = activitySource;
        _metrics = metrics;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogWorkerStarted("StatusNotifierWorker");

        await _submittedConsumer.StartConsumingAsync(async (expense) =>
        {
            TraceContextPropagation.InjectTraceContext(expense.TraceContext);

            using var activity = _activitySource.StartActivity("NotifySubmission", ActivityKind.Consumer);
            activity?.SetTag("expense.id", expense.ExpenseId.ToString());
            activity?.SetTag("notification.type", "submission");

            // Recuperar Baggage
            var userId = Baggage.GetBaggage("user.id");
            var requestId = Baggage.GetBaggage("request.id");
            if (!string.IsNullOrEmpty(userId)) activity?.SetTag("baggage.user.id", userId);
            if (!string.IsNullOrEmpty(requestId)) activity?.SetTag("baggage.request.id", requestId);

            using (var sendEmailActivity = _activitySource.StartActivity("SendEmail"))
            {
                await Task.Delay(100);
                
                // Métrica e log estruturado
                _metrics.RecordNotificationSent("email", true);
                _logger.LogNotificationSent(expense.ExpenseId, expense.UserId, "email_submission", true);
                
                _logger.LogInformation(
                    "[EMAIL SIMULADO] Usuário {UserId}: Despesa {ExpenseId} recebida e em análise. Valor: {Amount:C}",
                    expense.UserId, expense.ExpenseId, expense.Amount);
            }

            await Task.CompletedTask;
        });

        await _approvedConsumer.StartConsumingAsync(async (approval) =>
        {
            TraceContextPropagation.InjectTraceContext(approval.TraceContext);

            using var activity = _activitySource.StartActivity("NotifyApproval", ActivityKind.Consumer);
            activity?.SetTag("expense.id", approval.ExpenseId.ToString());
            activity?.SetTag("notification.type", "approval");
            activity?.SetTag("approval.status", approval.IsApproved);

            using (var sendEmailActivity = _activitySource.StartActivity("SendEmail"))
            {
                await Task.Delay(100);
                var status = approval.IsApproved ? "APROVADA" : "REJEITADA";
                
                // Métrica e log estruturado
                _metrics.RecordNotificationSent("email", true);
                _logger.LogNotificationSent(approval.ExpenseId, "user", "email_approval", true);
                
                _logger.LogInformation(
                    "[EMAIL SIMULADO] Despesa {ExpenseId} {Status}. Motivo: {Reason}",
                    approval.ExpenseId, status, approval.ApprovalReason);
            }

            await Task.CompletedTask;
        });

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(1000, stoppingToken);
        }
    }
}

