using System.Diagnostics;
using ExpenseManager.Shared.AWS;
using ExpenseManager.Shared.Observability;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.VerificationWorker;
using ExpenseManager.VerificationWorker.Data;
using ExpenseManager.VerificationWorker.Models;
using ExpenseManager.VerificationWorker.Services;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

var serviceName = "ExpenseManager.VerificationWorker";

// Configurar OpenTelemetry centralizado para Workers
builder.AddExpenseManagerWorkerOpenTelemetry(serviceName);

// Configurar AWS Services
builder.Services.AddAwsServices(builder.Configuration);

// Registrar serviços específicos do VerificationWorker
builder.Services.AddSingleton<DynamoDbService>();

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
var consumer = await RabbitMqExtensions.CreateConsumerAsync<OcrCompleted>(
    builder.Configuration, "ocr.completed", activitySource);
var publisher = await RabbitMqExtensions.CreatePublisherAsync(
    builder.Configuration, activitySource);

builder.Services.AddSingleton(consumer);
builder.Services.AddSingleton(publisher);

var host = builder.Build();
host.Run();
