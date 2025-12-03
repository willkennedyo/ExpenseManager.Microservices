using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Observability;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.RiskWorker;
using System.Diagnostics;

var builder = Host.CreateApplicationBuilder(args);

var serviceName = "ExpenseManager.RiskWorker";

// Configurar OpenTelemetry centralizado para Workers
builder.AddExpenseManagerWorkerOpenTelemetry(serviceName);

// Configurar Worker
builder.Services.AddHostedService<Worker>();

// Obter ActivitySource do DI
var serviceProvider = builder.Services.BuildServiceProvider();
var activitySource = serviceProvider.GetRequiredService<ActivitySource>();

// Criar consumer e publisher
var consumer = await RabbitMqExtensions.CreateConsumerAsync<ExpenseValidated>(
    builder.Configuration, "expense.validated.risk", activitySource);
var publisher = await RabbitMqExtensions.CreatePublisherAsync(
    builder.Configuration, activitySource);

builder.Services.AddSingleton(consumer);
builder.Services.AddSingleton(publisher);

var host = builder.Build();
host.Run();
