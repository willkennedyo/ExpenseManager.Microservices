using System.Diagnostics;
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using ExpenseManager.Shared.TraceContext;

namespace ExpenseManager.Shared.RabbitMq;

public class RabbitMqConsumer<T> : IAsyncDisposable
{
    private readonly IConnection _connection;
    private readonly IChannel _channel;
    private readonly ActivitySource? _activitySource;
    private readonly string _queueName;

    private RabbitMqConsumer(IConnection connection, IChannel channel, string queueName, ActivitySource? activitySource = null)
    {
        _connection = connection;
        _channel = channel;
        _queueName = queueName;
        _activitySource = activitySource;
    }

    public static async Task<RabbitMqConsumer<T>> CreateAsync(string host, string queueName, ActivitySource? activitySource = null)
    {
        var factory = new ConnectionFactory { HostName = host };
        var connection = await factory.CreateConnectionAsync();
        var channel = await connection.CreateChannelAsync();
        
        // Declarar exchange
        await channel.ExchangeDeclareAsync(
            exchange: "expense.events",
            type: "topic",
            durable: true,
            autoDelete: false,
            arguments: null);
        
        // Declarar fila (cria se não existir)
        await channel.QueueDeclareAsync(
            queue: queueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);
        
        // Extrair routing key base do nome da fila
        // Ex: "expense.validated.risk" -> bind to "expense.validated"
        // Ex: "ocr.completed" -> bind to "ocr.completed"
        var routingKey = GetRoutingKeyFromQueueName(queueName);
        
        // Criar binding entre exchange e fila
        await channel.QueueBindAsync(
            queue: queueName,
            exchange: "expense.events",
            routingKey: routingKey,
            arguments: null);
        
        return new RabbitMqConsumer<T>(connection, channel, queueName, activitySource);
    }

    public async Task StartConsumingAsync(Func<T, Task> messageHandler)
    {
        var consumer = new AsyncEventingBasicConsumer(_channel);
        
        consumer.ReceivedAsync += async (model, ea) =>
        {
            // A instrumentação RabbitMQ.Client.OpenTelemetry já cria spans automaticamente
            // Mas ainda precisamos extrair o traceparent para propagação manual se necessário
            Activity? activity = null;
            
            if (_activitySource != null)
            {
                var traceParent = ea.BasicProperties.Headers?.ContainsKey("traceparent") == true
                    ? Encoding.UTF8.GetString((byte[])ea.BasicProperties.Headers["traceparent"]!)
                    : null;

                activity = traceParent != null
                    ? _activitySource.StartActivity($"Process {_queueName}", ActivityKind.Consumer, traceParent)
                    : _activitySource.StartActivity($"Process {_queueName}", ActivityKind.Consumer);
                    
                activity?.SetTag("messaging.system", "rabbitmq");
                activity?.SetTag("messaging.source", _queueName);
            }

            try
            {
                var body = ea.Body.ToArray();
                var json = Encoding.UTF8.GetString(body);
                var message = JsonSerializer.Deserialize<T>(json);

                if (message != null)
                {
                    activity?.SetTag("messaging.message_payload_size_bytes", body.Length);
                    await messageHandler(message);
                }

                await _channel.BasicAckAsync(ea.DeliveryTag, false);
            }
            catch (Exception ex)
            {
                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                activity?.SetTag("exception.message", ex.Message);
                activity?.SetTag("exception.type", ex.GetType().FullName);
                await _channel.BasicNackAsync(ea.DeliveryTag, false, true);
            }
            finally
            {
                activity?.Dispose();
            }
        };

        await _channel.BasicConsumeAsync(queue: _queueName, autoAck: false, consumer: consumer);
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel != null)
            await _channel.CloseAsync();
        if (_connection != null)
            await _connection.CloseAsync();
        // Não dispose do ActivitySource - ele é gerenciado pelo DI container
    }

    private static string GetRoutingKeyFromQueueName(string queueName)
    {
        // Extrair routing key base do nome da fila removendo o sufixo do serviço
        // Padrão: "expense.validated.risk" -> "expense.validated"
        // Padrão: "expense.approved.notification" -> "expense.approved"
        // Padrão: "expense.risk.analyzed.approval" -> "expense.risk.analyzed"
        // Exceção: "ocr.completed" -> "ocr.completed"
        
        var parts = queueName.Split('.');
        if (parts.Length <= 2)
        {
            // Filas simples como "ocr.completed" ou "expense.submitted"
            return queueName;
        }
        
        // Filas compostas: remover o último segmento (sufixo do serviço)
        return string.Join(".", parts.Take(parts.Length - 1));
    }
}

