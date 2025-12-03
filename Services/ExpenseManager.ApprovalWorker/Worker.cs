using System.Collections.Concurrent;
using System.Diagnostics;
using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Logging;
using ExpenseManager.Shared.Metrics;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.Shared.TraceContext;

namespace ExpenseManager.ApprovalWorker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly RabbitMqConsumer<ExpenseValidated> _validatedConsumer;
    private readonly RabbitMqConsumer<ExpenseRiskAnalyzed> _riskConsumer;
    private readonly RabbitMqPublisher _publisher;
    private readonly ActivitySource _activitySource;
    private readonly ExpenseMetrics _metrics;

    private readonly ConcurrentDictionary<Guid, ValidationResult> _validationResults = new();
    private readonly ConcurrentDictionary<Guid, RiskResult> _riskResults = new();

    public Worker(
        ILogger<Worker> logger,
        RabbitMqConsumer<ExpenseValidated> validatedConsumer,
        RabbitMqConsumer<ExpenseRiskAnalyzed> riskConsumer,
        RabbitMqPublisher publisher,
        ActivitySource activitySource,
        ExpenseMetrics metrics)
    {
        _logger = logger;
        _validatedConsumer = validatedConsumer;
        _riskConsumer = riskConsumer;
        _publisher = publisher;
        _activitySource = activitySource;
        _metrics = metrics;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogWorkerStarted("ApprovalWorker");

        await _validatedConsumer.StartConsumingAsync(async (validated) =>
        {
            TraceContextPropagation.InjectTraceContext(validated.TraceContext);

            using var activity = _activitySource.StartActivity("ReceiveValidation", ActivityKind.Consumer);
            activity?.SetTag("expense.id", validated.ExpenseId.ToString());
            activity?.SetTag("validation.result", validated.IsValid);

            _validationResults[validated.ExpenseId] = new ValidationResult
            {
                IsValid = validated.IsValid,
                Errors = validated.ValidationErrors,
                TraceContext = validated.TraceContext
            };

            _logger.LogWorkerReceivedData(validated.ExpenseId, "ValidationResult", $"IsValid={validated.IsValid}");

            await TryMakeDecision(validated.ExpenseId);
        });

        await _riskConsumer.StartConsumingAsync(async (risk) =>
        {
            TraceContextPropagation.InjectTraceContext(risk.TraceContext);

            using var activity = _activitySource.StartActivity("ReceiveRiskAnalysis", ActivityKind.Consumer);
            activity?.SetTag("expense.id", risk.ExpenseId.ToString());
            activity?.SetTag("risk.score", risk.RiskScore);
            activity?.SetTag("risk.level", risk.RiskLevel);

            _riskResults[risk.ExpenseId] = new RiskResult
            {
                RiskScore = risk.RiskScore,
                RiskLevel = risk.RiskLevel,
                TraceContext = risk.TraceContext
            };

            _logger.LogWorkerReceivedData(risk.ExpenseId, "RiskAnalysis", $"Score={risk.RiskScore}, Level={risk.RiskLevel}");

            await TryMakeDecision(risk.ExpenseId);
        });

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(1000, stoppingToken);
        }
    }

    private async Task TryMakeDecision(Guid expenseId)
    {
        if (!_validationResults.TryGetValue(expenseId, out var validation) ||
            !_riskResults.TryGetValue(expenseId, out var risk))
        {
            _logger.LogAwaitingDecision(
                expenseId,
                _validationResults.ContainsKey(expenseId),
                _riskResults.ContainsKey(expenseId));
            return;
        }

        var startTime = DateTime.UtcNow;
        TraceContextPropagation.InjectTraceContext(validation.TraceContext ?? risk.TraceContext);

        using var activity = _activitySource.StartActivity("MakeDecision", ActivityKind.Internal);
        activity?.SetTag("expense.id", expenseId.ToString());

        await Task.Delay(100);

        bool isApproved;
        string reason;

        using (var evaluateActivity = _activitySource.StartActivity("EvaluateResults"))
        {
            isApproved = validation.IsValid && risk.RiskScore < 80;
            
            if (!validation.IsValid)
            {
                reason = $"Validação falhou: {string.Join(", ", validation.Errors)}";
            }
            else if (risk.RiskScore >= 80)
            {
                reason = $"Risco muito alto: {risk.RiskLevel} (Score: {risk.RiskScore})";
            }
            else
            {
                reason = $"Aprovação automática. Risco: {risk.RiskLevel} (Score: {risk.RiskScore})";
            }

            evaluateActivity?.SetTag("decision.approved", isApproved);
            evaluateActivity?.SetTag("decision.reason", reason);
        }

        activity?.SetTag("approval.status", isApproved);

        // Métricas
        var durationSeconds = (DateTime.UtcNow - startTime).TotalSeconds;
        if (isApproved)
        {
            _metrics.RecordExpenseApproved(risk.RiskLevel);
        }
        else
        {
            _metrics.RecordExpenseRejected(validation.IsValid ? "high_risk" : "validation_failed");
        }
        _metrics.RecordApprovalDecisionDuration(durationSeconds, isApproved);

        var approvalEvent = new ExpenseApproved
        {
            ExpenseId = expenseId,
            IsApproved = isApproved,
            ApprovalReason = reason,
            ApprovedAt = DateTime.UtcNow,
            TraceContext = TraceContextPropagation.ExtractTraceContext()
        };

        await _publisher.PublishAsync("expense.events", "expense.approved", approvalEvent);

        // Log estruturado
        _logger.LogApprovalDecision(expenseId, isApproved, reason);

        _validationResults.TryRemove(expenseId, out _);
        _riskResults.TryRemove(expenseId, out _);

        await Task.CompletedTask;
    }

    private class ValidationResult
    {
        public bool IsValid { get; set; }
        public List<string> Errors { get; set; } = new();
        public Dictionary<string, string>? TraceContext { get; set; }
    }

    private class RiskResult
    {
        public int RiskScore { get; set; }
        public string RiskLevel { get; set; } = string.Empty;
        public Dictionary<string, string>? TraceContext { get; set; }
    }
}

