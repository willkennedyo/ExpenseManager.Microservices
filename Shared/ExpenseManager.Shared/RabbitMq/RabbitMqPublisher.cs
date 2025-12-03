using System.Diagnostics;
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace ExpenseManager.Shared.RabbitMq;

public class RabbitMqPublisher : IAsyncDisposable
{
    private readonly IConnection _connection;
    private readonly IChannel _channel;
    private readonly ActivitySource? _activitySource;

    private RabbitMqPublisher(IConnection connection, IChannel channel, ActivitySource? activitySource = null)
    {
        _connection = connection;
        _channel = channel;
        _activitySource = activitySource;
    }

    public static async Task<RabbitMqPublisher> CreateAsync(string host, ActivitySource? activitySource = null)
    {
        var factory = new ConnectionFactory { HostName = host };
        var connection = await factory.CreateConnectionAsync();
        var channel = await connection.CreateChannelAsync();
        
        // Declarar exchange padrão
        await channel.ExchangeDeclareAsync(
            exchange: "expense.events",
            type: "topic",
            durable: true,
            autoDelete: false,
            arguments: null);
        
        return new RabbitMqPublisher(connection, channel, activitySource);
    }

    public async Task PublishAsync<T>(string exchange, string routingKey, T message)
    {
        // A instrumentação RabbitMQ.Client.OpenTelemetry já cria spans automaticamente
        // Mas ainda adicionamos o traceparent manualmente para compatibilidade
        using var activity = _activitySource?.StartActivity($"Publish {routingKey}", ActivityKind.Producer);
        
        var json = JsonSerializer.Serialize(message);
        var body = Encoding.UTF8.GetBytes(json);

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        // Adicionar traceparent aos headers se houver Activity atual
        var currentActivity = Activity.Current ?? activity;
        if (currentActivity != null)
        {
            properties.Headers = new Dictionary<string, object?>
            {
                ["traceparent"] = currentActivity.Id ?? string.Empty
            };
        }

        // Se não usar exchange (direct-to-queue), declarar a fila de destino
        if (string.IsNullOrEmpty(exchange))
        {
            await _channel.QueueDeclareAsync(
                queue: routingKey,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null);
        }

        await _channel.BasicPublishAsync(
            exchange: exchange,
            routingKey: routingKey,
            mandatory: false,
            basicProperties: properties,
            body: body
        );

        activity?.SetTag("messaging.system", "rabbitmq");
        activity?.SetTag("messaging.destination", routingKey);
        activity?.SetTag("messaging.message_payload_size_bytes", body.Length);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel != null)
            await _channel.CloseAsync();
        if (_connection != null)
            await _connection.CloseAsync();
        // Não dispose do ActivitySource - ele é gerenciado pelo DI container
    }
}

