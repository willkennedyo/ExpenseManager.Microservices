using ExpenseManager.ApprovalWorker;
using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Observability;
using ExpenseManager.Shared.RabbitMq;
using System.Diagnostics;

var builder = Host.CreateApplicationBuilder(args);

var serviceName = "ExpenseManager.ApprovalWorker";

// Configurar OpenTelemetry centralizado para Workers
builder.AddExpenseManagerWorkerOpenTelemetry(serviceName);

// Configurar Worker
builder.Services.AddHostedService<Worker>();

// Obter ActivitySource do DI
var serviceProvider = builder.Services.BuildServiceProvider();
var activitySource = serviceProvider.GetRequiredService<ActivitySource>();


// Criar consumers e publisher
var validatedConsumer = await RabbitMqExtensions.CreateConsumerAsync<ExpenseValidated>(
    builder.Configuration, "expense.validated.approval", activitySource);
var riskConsumer = await RabbitMqExtensions.CreateConsumerAsync<ExpenseRiskAnalyzed>(
    builder.Configuration, "expense.risk.analyzed.approval", activitySource);
var publisher = await RabbitMqExtensions.CreatePublisherAsync(
    builder.Configuration, activitySource);

builder.Services.AddSingleton(validatedConsumer);
builder.Services.AddSingleton(riskConsumer);
builder.Services.AddSingleton(publisher);

var host = builder.Build();
host.Run();
