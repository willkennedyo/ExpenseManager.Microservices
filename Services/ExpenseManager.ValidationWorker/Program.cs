using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Observability;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.ValidationWorker;
using System.Diagnostics;

var builder = Host.CreateApplicationBuilder(args);

var serviceName = "ExpenseManager.ValidationWorker";

// Configurar OpenTelemetry centralizado para Workers
builder.AddExpenseManagerWorkerOpenTelemetry(serviceName);

// Configurar Worker
builder.Services.AddHostedService<Worker>();

// Obter ActivitySource do DI (já foi registrado pelo AddExpenseManagerOpenTelemetry)
var serviceProvider = builder.Services.BuildServiceProvider();
var activitySource = serviceProvider.GetRequiredService<ActivitySource>();

// Criar consumer e publisher passando o ActivitySource
var consumer = await RabbitMqExtensions.CreateConsumerAsync<ExpenseSubmitted>(
    builder.Configuration, "expense.submitted", activitySource);
var publisher = await RabbitMqExtensions.CreatePublisherAsync(
    builder.Configuration, activitySource);

builder.Services.AddSingleton(consumer);
builder.Services.AddSingleton(publisher);

var host = builder.Build();
host.Run();
