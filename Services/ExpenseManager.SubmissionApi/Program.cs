using System.Diagnostics;
using ExpenseManager.Shared.AWS;
using ExpenseManager.Shared.Observability;
using ExpenseManager.Shared.Observability.HealthChecks;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.SubmissionApi.Data;
using ExpenseManager.SubmissionApi.Services;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

var serviceName = "ExpenseManager.SubmissionApi";

// Configurar OpenTelemetry centralizado
builder.Services.AddExpenseManagerOpenTelemetry(builder.Configuration, serviceName);

// Configurar Controllers e Swagger
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Configurar DbContext com interceptor
builder.Services.AddDbContext<ExpenseDbContext>((serviceProvider, options) =>
{
    var activitySource = serviceProvider.GetRequiredService<ActivitySource>();
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    options.UseNpgsql(connectionString)
           .AddInterceptors(new ExpenseManager.Shared.Observability.ObservabilityInterceptor(activitySource));
});

// Configurar AWS Services (opcional)
builder.Services.AddAwsServices(builder.Configuration);

// Registrar serviços específicos da API (se AWS configurado)
var awsAccessKey = builder.Configuration["AWS_ACCESS_KEY_ID"];
var awsSecretKey = builder.Configuration["AWS_SECRET_ACCESS_KEY"];
if (!string.IsNullOrEmpty(awsAccessKey) && !string.IsNullOrEmpty(awsSecretKey))
{
    builder.Services.AddSingleton<S3Service>();
    builder.Services.AddSingleton<SqsPublisher>();
}

// Obter ActivitySource do DI (já foi registrado pelo AddExpenseManagerOpenTelemetry)
var serviceProvider = builder.Services.BuildServiceProvider();
var activitySource = serviceProvider.GetRequiredService<ActivitySource>();

// Criar publisher passando o ActivitySource
var publisher = await RabbitMqExtensions.CreatePublisherAsync(
    builder.Configuration, activitySource);
builder.Services.AddSingleton(publisher);

// Configure Health Checks
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

builder.Services.AddHealthChecks()
    .AddNpgSql(
        connectionString ?? "Host=localhost;Database=ExpenseManager;Username=postgres;Password=postgres",
        name: "database",
        failureStatus: HealthStatus.Degraded,
        tags: new[] { "db", "postgresql" })
    .AddCheck<CustomHealthCheck>("custom-logic", tags: new[] { "custom" });

builder.Services.AddSingleton<IHealthCheckPublisher, HealthCheckPublisher>();
builder.Services.Configure<HealthCheckPublisherOptions>(options =>
{
    options.Delay = TimeSpan.FromSeconds(10);
    options.Period = TimeSpan.FromSeconds(30);
});

var app = builder.Build();

// Criar banco de dados
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ExpenseDbContext>();
    db.Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Adicionar request-id no response
app.Use(async (context, next) =>
{
    context.Response.Headers.Append("request-id", Activity.Current?.TraceId.ToString() ?? string.Empty);
    await next();
});

// Health Check Endpoints
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse,
    Predicate = _ => true
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("db") || check.Tags.Contains("messaging")
});

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false  // Apenas verifica se processo está vivo
});

app.MapControllers();

app.Run();
