using System.Diagnostics;
using ExpenseManager.PostApprovalWorker;
using ExpenseManager.PostApprovalWorker.Data;
using ExpenseManager.Shared.Events;
using ExpenseManager.Shared.Observability;
using ExpenseManager.Shared.RabbitMq;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

var serviceName = "ExpenseManager.PostApprovalWorker";

// Configurar OpenTelemetry centralizado para Workers
builder.AddExpenseManagerWorkerOpenTelemetry(serviceName);

// Configurar DbContext com interceptor
builder.Services.AddDbContext<ExpenseDbContext>((serviceProvider, options) =>
{
    var activitySource = serviceProvider.GetRequiredService<ActivitySource>();
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    options.UseNpgsql(connectionString)
           .AddInterceptors(new ExpenseManager.Shared.Observability.ObservabilityInterceptor(activitySource));
});

// Configurar Worker
builder.Services.AddHostedService<Worker>();

// Obter ActivitySource do DI
var serviceProvider = builder.Services.BuildServiceProvider();
var activitySource = serviceProvider.GetRequiredService<ActivitySource>();

// Criar consumer e publisher
var consumer = await RabbitMqExtensions.CreateConsumerAsync<ExpenseApproved>(
    builder.Configuration, "expense.approved", activitySource);
var publisher = await RabbitMqExtensions.CreatePublisherAsync(
    builder.Configuration, activitySource);

builder.Services.AddSingleton(consumer);
builder.Services.AddSingleton(publisher);

var host = builder.Build();
host.Run();
