using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace ExpenseManager.Shared.Observability.HealthChecks;

public class CustomHealthCheck : IHealthCheck
{
    private readonly ILogger<CustomHealthCheck> _logger;

    public CustomHealthCheck(ILogger<CustomHealthCheck> logger)
    {
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Verificar uso de memória
            var workingSet = System.Diagnostics.Process.GetCurrentProcess().WorkingSet64;
            var maxMemory = 500 * 1024 * 1024; // 500 MB

            if (workingSet > maxMemory)
            {
                return HealthCheckResult.Degraded(
                    description: $"Alto uso de memória: {workingSet / 1024 / 1024} MB",
                    data: new Dictionary<string, object>
                    {
                        { "workingSet", workingSet },
                        { "threshold", maxMemory }
                    });
            }

            return HealthCheckResult.Healthy(
                description: "Todos os sistemas operacionais",
                data: new Dictionary<string, object>
                {
                    { "workingSet", workingSet }
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Health check falhou");
            return HealthCheckResult.Unhealthy(
                description: "Health check falhou",
                exception: ex);
        }
    }
}

