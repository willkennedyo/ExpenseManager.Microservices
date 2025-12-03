using Amazon.DynamoDBv2;
using Amazon.S3;
using Amazon.SQS;
using Amazon.Textract;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseManager.Shared.AWS;

public static class AwsExtensions
{
    public static IServiceCollection AddAwsServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var awsAccessKey = configuration["AWS_ACCESS_KEY_ID"];
        var awsSecretKey = configuration["AWS_SECRET_ACCESS_KEY"];
        var awsRegion = configuration["AWS_REGION"] ?? "us-east-1";

        if (string.IsNullOrEmpty(awsAccessKey) || string.IsNullOrEmpty(awsSecretKey))
        {
            // AWS não configurado, retornar sem registrar serviços
            return services;
        }

        // Registrar clientes AWS
        services.AddSingleton<IAmazonS3>(sp =>
            new AmazonS3Client(
                awsAccessKey,
                awsSecretKey,
                Amazon.RegionEndpoint.GetBySystemName(awsRegion)));

        services.AddSingleton<IAmazonSQS>(sp =>
            new AmazonSQSClient(
                awsAccessKey,
                awsSecretKey,
                Amazon.RegionEndpoint.GetBySystemName(awsRegion)));

        services.AddSingleton<IAmazonDynamoDB>(sp =>
            new AmazonDynamoDBClient(
                awsAccessKey,
                awsSecretKey,
                Amazon.RegionEndpoint.GetBySystemName(awsRegion)));

        services.AddSingleton<IAmazonTextract>(sp =>
            new AmazonTextractClient(
                awsAccessKey,
                awsSecretKey,
                Amazon.RegionEndpoint.GetBySystemName(awsRegion)));

        return services;
    }
}

