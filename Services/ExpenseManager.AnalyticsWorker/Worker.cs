using System.Diagnostics;
using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Logging;
using ExpenseManager.Shared.Metrics;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.Shared.TraceContext;

namespace ExpenseManager.AnalyticsWorker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly RabbitMqConsumer<ExpenseFinalized> _consumer;
    private readonly ActivitySource _activitySource;
    private readonly MetricsCollector _metricsCollector;
    private readonly ExpenseMetrics _expenseMetrics;

    public Worker(
        ILogger<Worker> logger,
        RabbitMqConsumer<ExpenseFinalized> consumer,
        ActivitySource activitySource,
        MetricsCollector metricsCollector,
        ExpenseMetrics expenseMetrics)
    {
        _logger = logger;
        _consumer = consumer;
        _activitySource = activitySource;
        _metricsCollector = metricsCollector;
        _expenseMetrics = expenseMetrics;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogWorkerStarted("AnalyticsWorker");

        await _consumer.StartConsumingAsync(async (expense) =>
        {
            TraceContextPropagation.InjectTraceContext(expense.TraceContext);

            using var activity = _activitySource.StartActivity("AggregateMetrics", ActivityKind.Consumer);
            activity?.SetTag("expense.id", expense.ExpenseId.ToString());
            activity?.SetTag("expense.amount", expense.Amount);

            _logger.LogInformation(
                "Agregando métricas para despesa {ExpenseId} - Valor: {Amount:C}",
                expense.ExpenseId, expense.Amount);

            using (var updateDashboardActivity = _activitySource.StartActivity("UpdateDashboard"))
            {
                await Task.Delay(150);
                
                _metricsCollector.IncrementApprovedCount();
                _metricsCollector.AddApprovedAmount(expense.Amount);
                
                updateDashboardActivity?.SetTag("metrics.total_count", _metricsCollector.TotalApprovedCount);
                updateDashboardActivity?.SetTag("metrics.total_amount", _metricsCollector.TotalApprovedAmount);
                
                _logger.LogInformation(
                    "[MÉTRICAS] Total de despesas aprovadas: {Count}, Valor total: {Total:C}",
                    _metricsCollector.TotalApprovedCount,
                    _metricsCollector.TotalApprovedAmount);
            }

            activity?.SetTag("analytics.processed", true);

            // Métrica customizada
            _expenseMetrics.RecordAnalyticsEventProcessed("expense_finalized");

            // Log estruturado
            _logger.LogAnalyticsEventProcessed(expense.ExpenseId, "expense_finalized");
            _logger.LogAnalyticsAggregation("daily", _metricsCollector.TotalApprovedCount, _metricsCollector.TotalApprovedAmount);

            await Task.CompletedTask;
        });

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(1000, stoppingToken);
        }
    }
}

public class MetricsCollector
{
    private int _totalApprovedCount = 0;
    private decimal _totalApprovedAmount = 0m;
    private readonly object _lock = new();

    public int TotalApprovedCount
    {
        get { lock (_lock) return _totalApprovedCount; }
    }

    public decimal TotalApprovedAmount
    {
        get { lock (_lock) return _totalApprovedAmount; }
    }

    public void IncrementApprovedCount()
    {
        lock (_lock)
        {
            _totalApprovedCount++;
        }
    }

    public void AddApprovedAmount(decimal amount)
    {
        lock (_lock)
        {
            _totalApprovedAmount += amount;
        }
    }
}

