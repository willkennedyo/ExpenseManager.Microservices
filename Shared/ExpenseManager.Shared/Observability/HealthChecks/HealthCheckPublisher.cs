using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using ExpenseManager.Shared.Metrics;

namespace ExpenseManager.Shared.Observability.HealthChecks;

public class HealthCheckPublisher : IHealthCheckPublisher
{
    private readonly ExpenseMetrics _metrics;
    private readonly ILogger<HealthCheckPublisher> _logger;

    public HealthCheckPublisher(ExpenseMetrics metrics, ILogger<HealthCheckPublisher> logger)
    {
        _metrics = metrics;
        _logger = logger;
    }

    public Task PublishAsync(HealthReport report, CancellationToken cancellationToken)
    {
        var isHealthy = report.Status == HealthStatus.Healthy;
        _metrics.UpdateHealthStatus(isHealthy);

        _logger.LogInformation(
            "Health check completado: Status={Status}, Duration={Duration}ms, Checks={CheckCount}",
            report.Status,
            report.TotalDuration.TotalMilliseconds,
            report.Entries.Count);

        // Log checks individuais se não saudáveis
        foreach (var entry in report.Entries.Where(e => e.Value.Status != HealthStatus.Healthy))
        {
            _logger.LogWarning(
                "Health check '{CheckName}' está {Status}: {Description}",
                entry.Key,
                entry.Value.Status,
                entry.Value.Description);
        }

        return Task.CompletedTask;
    }
}

