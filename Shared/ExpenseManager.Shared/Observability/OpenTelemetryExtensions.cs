using ExpenseManager.Shared.Metrics;
using ExpenseManager.Shared.Observability.Configurations;
using ExpenseManager.Shared.TraceContext;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using OpenTelemetry.Extensions.AWS.Trace;
using OpenTelemetry.Resources;
using System.Diagnostics;

namespace ExpenseManager.Shared.Observability;

public static class OpenTelemetryExtensions
{
    public static IServiceCollection AddExpenseManagerOpenTelemetry(
        this IServiceCollection services,
        IConfiguration configuration,
        string serviceName)
    {
        Sdk.SetDefaultTextMapPropagator(new CompositeTextMapPropagator(
            [  
                new BaggagePropagator(),
                new AWSXRayPropagator(),
                new TraceContextPropagator(),
                new AWSTraceContextPropagator()
            ]));

        // Criar e registrar ActivitySource
        var activitySource = new ActivitySource(serviceName);
        services.AddSingleton(activitySource);

        // Criar e registrar ExpenseMetrics
        services.AddSingleton<ExpenseMetrics>();

        // Ler configurações
        var settings = configuration.GetSection("OpenTelemetry").Get<OpenTelemetrySettings>()
            ?? new OpenTelemetrySettings();

        // Se Instrumentations estiver vazio, usar padrões baseados no tipo de serviço
        if (settings.Instrumentations == null || settings.Instrumentations.Length == 0)
        {
            settings.Instrumentations = ["Runtime", "Process"];
        }

        // Criar ResourceBuilder comum
        var resourceBuilder = ResourceBuilder.CreateDefault()
            .AddService(serviceName)
            .AddAttributes(new[]
            {
                new KeyValuePair<string, object>("service.namespace", settings.ServiceNamespace),
                new KeyValuePair<string, object>("deployment.environment", settings.DeploymentEnvironment)
            });

        // Configurar OpenTelemetry
        services.AddOpenTelemetry()
            .WithTracing(tracerProviderBuilder =>
            {
                tracerProviderBuilder.ConfigureTracing(settings, resourceBuilder, serviceName);
            })
            .WithMetrics(metricsBuilder =>
            {
                metricsBuilder.ConfigureMetrics(settings, resourceBuilder);
            });


        // Configurar Logging
        services.AddLogging(loggingBuilder =>
        {

            loggingBuilder.AddEventSourceLogger();
            loggingBuilder.AddOpenTelemetry(options =>
            {
                options.ConfigureLogs(settings, resourceBuilder);
            });
        });

        return services;
    }
    
    /// <summary>
    /// Configuração OpenTelemetry específica para Workers (Host.CreateApplicationBuilder)
    /// </summary>
    public static HostApplicationBuilder AddExpenseManagerWorkerOpenTelemetry(
        this HostApplicationBuilder builder,
        string serviceName)
    {
        Sdk.SetDefaultTextMapPropagator(new CompositeTextMapPropagator(
            [  
                new BaggagePropagator(),
                new AWSXRayPropagator(),
                new TraceContextPropagator(),
                new AWSTraceContextPropagator()
            ]));

        // Criar e registrar ActivitySource
        var activitySource = new ActivitySource(serviceName);
        builder.Services.AddSingleton(activitySource);

        // Criar e registrar ExpenseMetrics
        builder.Services.AddSingleton<ExpenseMetrics>();

        // Ler configurações
        var settings = builder.Configuration.GetSection("OpenTelemetry").Get<OpenTelemetrySettings>()
            ?? new OpenTelemetrySettings();

        if (settings.Instrumentations == null || settings.Instrumentations.Length == 0)
        {
            settings.Instrumentations = ["Runtime", "Process"];
        }

        // Criar ResourceBuilder comum
        var resourceBuilder = ResourceBuilder.CreateDefault()
            .AddService(serviceName)
            .AddAttributes(new[]
            {
                new KeyValuePair<string, object>("service.namespace", settings.ServiceNamespace),
                new KeyValuePair<string, object>("deployment.environment", settings.DeploymentEnvironment)
            });

        // Configurar OpenTelemetry
        builder.Services.AddOpenTelemetry()
            .WithTracing(tracerProviderBuilder =>
            {
                tracerProviderBuilder.ConfigureTracing(settings, resourceBuilder, serviceName);
            })
            .WithMetrics(metricsBuilder =>
            {
                metricsBuilder.ConfigureMetrics(settings, resourceBuilder);
            });

        // Configurar Logging (forma correta para HostApplicationBuilder)
        builder.Logging.ClearProviders();
        builder.Logging.AddEventSourceLogger();
        builder.Logging.AddOpenTelemetry(options =>
        {
            options.ConfigureLogs(settings, resourceBuilder);
        });

        return builder;
    }
}

