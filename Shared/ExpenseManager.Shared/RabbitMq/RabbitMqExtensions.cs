using Microsoft.Extensions.Configuration;
using System.Diagnostics;

namespace ExpenseManager.Shared.RabbitMq;

public static class RabbitMqExtensions
{
    public static async Task<RabbitMqConsumer<T>> CreateConsumerAsync<T>(
        IConfiguration configuration,
        string queueName,
        ActivitySource? activitySource = null)
    {
        var host = configuration["RabbitMQ:Host"] ?? "localhost";
        return await RabbitMqConsumer<T>.CreateAsync(host, queueName, activitySource);
    }

    public static async Task<RabbitMqPublisher> CreatePublisherAsync(
        IConfiguration configuration,
        ActivitySource? activitySource = null)
    {
        var host = configuration["RabbitMQ:Host"] ?? "localhost";
        return await RabbitMqPublisher.CreateAsync(host, activitySource);
    }
}

