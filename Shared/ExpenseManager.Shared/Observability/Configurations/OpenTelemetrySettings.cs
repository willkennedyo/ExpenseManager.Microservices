namespace ExpenseManager.Shared.Observability.Configurations;

public class OpenTelemetrySettings
{
    public string OtlpEndpoint { get; set; } = "http://localhost:4317";
    public string ServiceNamespace { get; set; } = "ExpenseManager";
    public string DeploymentEnvironment { get; set; } = "local";
    public string[] Instrumentations { get; set; } = Array.Empty<string>();
}

