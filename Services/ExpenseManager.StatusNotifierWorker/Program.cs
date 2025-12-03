using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Observability;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.StatusNotifierWorker;
using System.Diagnostics;

var builder = Host.CreateApplicationBuilder(args);

var serviceName = "ExpenseManager.StatusNotifierWorker";

// Configurar OpenTelemetry centralizado para Workers
builder.AddExpenseManagerWorkerOpenTelemetry(serviceName);

// Configurar Worker
builder.Services.AddHostedService<Worker>();

// Obter ActivitySource do DI
var serviceProvider = builder.Services.BuildServiceProvider();
var activitySource = serviceProvider.GetRequiredService<ActivitySource>();

// Criar consumers
var submittedConsumer = await RabbitMqExtensions.CreateConsumerAsync<ExpenseSubmitted>(
    builder.Configuration, "expense.validated.notification", activitySource);
var approvedConsumer = await RabbitMqExtensions.CreateConsumerAsync<ExpenseApproved>(
    builder.Configuration, "expense.approved.notification", activitySource);

builder.Services.AddSingleton(submittedConsumer);
builder.Services.AddSingleton(approvedConsumer);

var host = builder.Build();
host.Run();
