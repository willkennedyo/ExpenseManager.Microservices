using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Observability;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.AnalyticsWorker;
using System.Diagnostics;

var builder = Host.CreateApplicationBuilder(args);

var serviceName = "ExpenseManager.AnalyticsWorker";

// Configurar OpenTelemetry centralizado para Workers
builder.AddExpenseManagerWorkerOpenTelemetry(serviceName);

// Registrar MetricsCollector
builder.Services.AddSingleton<MetricsCollector>();

// Configurar Worker
builder.Services.AddHostedService<Worker>();

// Obter ActivitySource do DI
var serviceProvider = builder.Services.BuildServiceProvider();
var activitySource = serviceProvider.GetRequiredService<ActivitySource>();

// Criar consumer
var consumer = await RabbitMqExtensions.CreateConsumerAsync<ExpenseFinalized>(
    builder.Configuration, "expense.finalized.analytics", activitySource);

builder.Services.AddSingleton(consumer);

var host = builder.Build();
host.Run();
