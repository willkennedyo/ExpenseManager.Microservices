using System.Diagnostics;
using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Logging;
using ExpenseManager.Shared.Metrics;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.Shared.TraceContext;
using OpenTelemetry;

namespace ExpenseManager.RiskWorker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly RabbitMqConsumer<ExpenseValidated> _consumer;
    private readonly RabbitMqPublisher _publisher;
    private readonly ActivitySource _activitySource;
    private readonly ExpenseMetrics _metrics;

    public Worker(
        ILogger<Worker> logger,
        RabbitMqConsumer<ExpenseValidated> consumer,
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
        _logger.LogWorkerStarted("RiskAnalysisWorker");

        await _consumer.StartConsumingAsync(async (validated) =>
        {
            var startTime = DateTime.UtcNow;
            TraceContextPropagation.InjectTraceContext(validated.TraceContext);

            using var activity = _activitySource.StartActivity("AnalyzeRisk", ActivityKind.Consumer);
            activity?.SetTag("expense.id", validated.ExpenseId.ToString());
            activity?.SetTag("validation.is_valid", validated.IsValid);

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

            if (!validated.IsValid)
            {
                _logger.LogWorkerReceivedData(validated.ExpenseId, "Invalid", "Skipping risk analysis");
                return;
            }

            _logger.LogRiskAnalysisStarted(validated.ExpenseId);

            int riskScore;
            string riskLevel;

            using (var calculateScoreActivity = _activitySource.StartActivity("CalculateRiskScore"))
            {
                await Task.Delay(300);

                // Simulando análise de risco baseada em padrões
                var random = new Random();
                riskScore = random.Next(0, 100);

                if (riskScore < 30)
                {
                    riskLevel = "LOW";
                }
                else if (riskScore <= 70)
                {
                    riskLevel = "MEDIUM";
                }
                else
                {
                    riskLevel = "HIGH";
                }

                calculateScoreActivity?.SetTag("risk.score", riskScore);
                calculateScoreActivity?.SetTag("risk.level", riskLevel);
            }

            activity?.SetTag("risk.score", riskScore);
            activity?.SetTag("risk.level", riskLevel);

            // Métricas
            var durationSeconds = (DateTime.UtcNow - startTime).TotalSeconds;
            _metrics.RecordRiskAnalysisDuration(durationSeconds, riskLevel);
            _metrics.UpdateRiskScore(riskScore);

            var riskAnalyzedEvent = new ExpenseRiskAnalyzed
            {
                ExpenseId = validated.ExpenseId,
                RiskScore = riskScore,
                RiskLevel = riskLevel,
                AnalyzedAt = DateTime.UtcNow,
                TraceContext = TraceContextPropagation.ExtractTraceContext()
            };

            await _publisher.PublishAsync("expense.events", "expense.risk.analyzed", riskAnalyzedEvent);

            // Log estruturado
            _logger.LogRiskAnalysisCompleted(validated.ExpenseId, riskScore, riskLevel);
            
            if (riskScore >= 80)
            {
                _logger.LogHighRiskDetected(validated.ExpenseId, riskScore);
            }

            await Task.CompletedTask;
        });

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(1000, stoppingToken);
        }
    }
}

