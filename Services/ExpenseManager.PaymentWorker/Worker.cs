using System.Diagnostics;
using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Logging;
using ExpenseManager.Shared.Metrics;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.Shared.TraceContext;

namespace ExpenseManager.PaymentWorker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly RabbitMqConsumer<ExpenseFinalized> _consumer;
    private readonly ActivitySource _activitySource;
    private readonly ExpenseMetrics _metrics;

    public Worker(
        ILogger<Worker> logger,
        RabbitMqConsumer<ExpenseFinalized> consumer,
        ActivitySource activitySource,
        ExpenseMetrics metrics)
    {
        _logger = logger;
        _consumer = consumer;
        _activitySource = activitySource;
        _metrics = metrics;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogWorkerStarted("PaymentWorker");

        await _consumer.StartConsumingAsync(async (expense) =>
        {
            var startTime = DateTime.UtcNow;
            TraceContextPropagation.InjectTraceContext(expense.TraceContext);

            using var activity = _activitySource.StartActivity("SchedulePayment", ActivityKind.Consumer);
            activity?.SetTag("expense.id", expense.ExpenseId.ToString());
            activity?.SetTag("expense.amount", expense.Amount);
            activity?.SetTag("expense.user_id", expense.UserId);

            _logger.LogPaymentStarted(expense.ExpenseId, expense.Amount);

            var paymentId = Guid.NewGuid();
            
            using (var callPaymentApiActivity = _activitySource.StartActivity("CallPaymentAPI"))
            {
                await Task.Delay(200);
                
                var scheduledDate = DateTime.UtcNow.AddDays(5);
                
                callPaymentApiActivity?.SetTag("payment.id", paymentId.ToString());
                callPaymentApiActivity?.SetTag("payment.scheduled_date", scheduledDate.ToString("o"));
                
                _logger.LogInformation(
                    "[PAGAMENTO SIMULADO] Payment ID: {PaymentId}, Agendado para: {ScheduledDate}, Valor: {Amount:C}",
                    paymentId, scheduledDate, expense.Amount);
            }

            activity?.SetTag("payment.status", "scheduled");

            // Métricas
            var durationSeconds = (DateTime.UtcNow - startTime).TotalSeconds;
            _metrics.RecordPaymentProcessed(true);
            _metrics.RecordPaymentDuration(durationSeconds, true);

            // Log estruturado
            _logger.LogPaymentProcessed(expense.ExpenseId, true, paymentId.ToString());

            await Task.CompletedTask;
        });

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(1000, stoppingToken);
        }
    }
}

