using ExpenseManager.OcrWorker;
using ExpenseManager.OcrWorker.Models;
using ExpenseManager.OcrWorker.Services;
using ExpenseManager.Shared.AWS;
using ExpenseManager.Shared.Observability;
using ExpenseManager.Shared.RabbitMq;
using System.Diagnostics;

var builder = Host.CreateApplicationBuilder(args);

var serviceName = "ExpenseManager.OcrWorker";

// Configurar OpenTelemetry centralizado para Workers
builder.AddExpenseManagerWorkerOpenTelemetry(serviceName);

// Configurar AWS Services
builder.Services.AddAwsServices(builder.Configuration);

// Registrar serviços específicos do OCR
builder.Services.AddSingleton<S3Service>();
builder.Services.AddSingleton<SqsConsumer>();
builder.Services.AddSingleton<TextractService>();
builder.Services.AddSingleton<DynamoDbService>();

// Configurar Worker
builder.Services.AddHostedService<Worker>();

// Obter ActivitySource do DI para passar para o publisher
var serviceProvider = builder.Services.BuildServiceProvider();
var activitySource = serviceProvider.GetRequiredService<ActivitySource>();

// Criar publisher
var publisher = await RabbitMqExtensions.CreatePublisherAsync(
    builder.Configuration, activitySource);

builder.Services.AddSingleton(publisher);

var host = builder.Build();
host.Run();
