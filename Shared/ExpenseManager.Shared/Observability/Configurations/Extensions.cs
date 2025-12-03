using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace ExpenseManager.Shared.Observability.Configurations;

public static class Extensions
{
    public static TracerProviderBuilder ConfigureTracing(
        this TracerProviderBuilder tracerProvider,
        OpenTelemetrySettings settings,
        ResourceBuilder resourceBuilder,
        string serviceName)
    {
        tracerProvider
            .SetResourceBuilder(resourceBuilder)
            .AddSource(serviceName)
                //.SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(0.05)))
                .AddRabbitMQInstrumentation()
                .AddAspNetCoreInstrumentation()
                .AddEntityFrameworkCoreInstrumentation(options =>
                {
                    // Enrich spans do EF Core com peer.service para Service Graph
                    options.EnrichWithIDbCommand = (activity, command) =>
                    {
                        // Identifica o tipo de banco de dados
                        var dbSystem = activity.GetTagItem("db.system")?.ToString();
                        
                        if (!string.IsNullOrEmpty(dbSystem))
                        {
                            // Define peer.service baseado no tipo de banco
                            var peerService = dbSystem switch
                            {
                                "postgresql" => "PostgreSQL",
                                "mysql" => "MySQL",
                                "sqlserver" => "SQLServer",
                                "sqlite" => "SQLite",
                                _ => dbSystem
                            };
                            
                            activity.SetTag("peer.service", peerService);
                            
                            // Adiciona também db.name como tag adicional para melhor identificação
                            if (command.Connection?.Database != null)
                            {
                                activity.SetTag("db.instance", command.Connection.Database);
                            }
                        }
                    };
                })
                .AddXRayTraceId()
                .AddAWSInstrumentation()
                .AddHttpClientInstrumentation();

        //foreach (var instrumentation in settings.Instrumentations)
        //{
        //    switch (instrumentation.ToLowerInvariant())
        //    {
        //        case "aspnetcore":
        //            tracerProvider.AddAspNetCoreInstrumentation();
        //            break;
        //        case "httpclient":
        //            tracerProvider.AddHttpClientInstrumentation();
        //            break;
        //        case "entityframeworkcore":
        //            tracerProvider.AddEntityFrameworkCoreInstrumentation();
        //            break;
        //        case "aws":
        //            tracerProvider.AddAWSInstrumentation();
        //            tracerProvider.AddXRayTraceId();
        //            break;
        //    }
        //}

        tracerProvider.AddOtlpExporter(options =>
        {
            options.Endpoint = new Uri(settings.OtlpEndpoint);
        });

        return tracerProvider;
    }

    internal static MeterProviderBuilder ConfigureMetrics(
        this MeterProviderBuilder meterProvider,
        OpenTelemetrySettings settings,
        ResourceBuilder resourceBuilder)
    {
        meterProvider
            .SetResourceBuilder(resourceBuilder)
            .AddMeter("expensemanager.metrics")
            ;//.SetExemplarFilter(ExemplarFilterType.TraceBased);

        meterProvider.AddRuntimeInstrumentation()
           .AddProcessInstrumentation()
           .AddAspNetCoreInstrumentation()
           .AddHttpClientInstrumentation()
           .AddAWSInstrumentation();

        //foreach (var instrumentation in settings.Instrumentations)
        //{
        //    switch (instrumentation.ToLowerInvariant())
        //    {
        //        case "runtime":
        //            meterProvider.AddRuntimeInstrumentation();
        //            break;
        //        case "process":
        //            meterProvider.AddProcessInstrumentation();
        //            break;
        //        case "aspnetcore":
        //            meterProvider.AddAspNetCoreInstrumentation();
        //            break;
        //        case "httpclient":
        //            meterProvider.AddHttpClientInstrumentation();
        //            break;
        //        case "aws":
        //            meterProvider.AddAWSInstrumentation();
        //            break;
        //    }
        //}

        meterProvider.AddOtlpExporter(options =>
        {
            options.Endpoint = new Uri(settings.OtlpEndpoint);
        });

        return meterProvider;
    }

    internal static OpenTelemetryLoggerOptions ConfigureLogs(
        this OpenTelemetryLoggerOptions loggerOptions,
        OpenTelemetrySettings settings,
        ResourceBuilder resourceBuilder)
    {
        loggerOptions
            .SetResourceBuilder(resourceBuilder)
            .AddOtlpExporter(exporterOptions =>
            {
                exporterOptions.Endpoint = new Uri(settings.OtlpEndpoint);
            });

        loggerOptions.IncludeFormattedMessage = true;
        loggerOptions.IncludeScopes = true;
        loggerOptions.ParseStateValues = true;

        return loggerOptions;
    }
}

