using ExpenseManager.OcrWorker.Models;
using ExpenseManager.OcrWorker.Services;
using ExpenseManager.Shared.Logging;
using ExpenseManager.Shared.RabbitMq;
using ExpenseManager.Shared.TraceContext;
using System.Diagnostics;
using System.Text.Json;

namespace ExpenseManager.OcrWorker;

public class Worker(
    ILogger<Worker> logger,
    SqsConsumer sqsConsumer,
    S3Service s3Service,
    TextractService textractService,
    DynamoDbService dynamoDbService,
    RabbitMqPublisher rabbitPublisher) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogOcrWorkerStarted(DateTime.UtcNow);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var messages = await sqsConsumer.ReceiveMessagesAsync(stoppingToken);

                foreach (var message in messages)
                {
                    var startTime = DateTime.UtcNow;

                    // Create activity with correct parent context from SQS message
                    using var activity = sqsConsumer.StartActivityFromMessage(message, "ProcessOcrRequest");

                    try
                    {
                        var request = JsonSerializer.Deserialize<ExpenseOcrRequest>(message.Body, 
                            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                        if (request == null)
                        {
                            logger.LogSqsMessageDeserializationFailed(message.MessageId);
                            await sqsConsumer.DeleteMessageAsync(message, stoppingToken);
                            continue;
                        }

                        activity?.SetTag("expense.id", request.ExpenseId.ToString());
                        activity?.SetTag("receipt.s3_key", request.ReceiptS3Key);

                        logger.LogOcrRequestReceived(request.ExpenseId, request.ReceiptS3Key);

                        // Download da imagem do S3
                        var imageBytes = await s3Service.DownloadAsync(request.ReceiptS3Key, stoppingToken);

                        // Processar com Textract
                        var ocrResult = await textractService.AnalyzeExpenseAsync(
                            request.ExpenseId, 
                            request.ReceiptS3Key, 
                            stoppingToken);

                        // Salvar resultado no DynamoDB
                        await dynamoDbService.SaveOcrResultAsync(ocrResult, stoppingToken);

                        // Publicar evento no RabbitMQ
                        var ocrCompleted = new OcrCompleted
                        {
                            ExpenseId = request.ExpenseId,
                            Amount = ocrResult.TotalAmount,
                            Date = ocrResult.Date,
                            Confidence = ocrResult.Confidence,
                            TraceContext = TraceContextPropagation.ExtractTraceContext()
                        };

                        await rabbitPublisher.PublishAsync("expense.events", "ocr.completed", ocrCompleted);

                        // Deletar mensagem do SQS
                        await sqsConsumer.DeleteMessageAsync(message, stoppingToken);

                        var durationSeconds = (DateTime.UtcNow - startTime).TotalSeconds;
                        
                        activity?.SetTag("ocr.duration_seconds", durationSeconds);
                        activity?.SetTag("ocr.success", true);
                        
                        logger.LogOcrProcessingCompleted(request.ExpenseId, durationSeconds, ocrResult.TotalAmount ?? 0m, (double)ocrResult.Confidence);
                    }
                    catch (Exception ex)
                    {
                        activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                        activity?.AddException(ex);
                        activity?.SetTag("ocr.success", false);
                        
                        logger.LogOcrProcessingFailed(message.MessageId, ex);
                        
                        // Não deletar a mensagem para reprocessamento (com DLQ configurado no SQS)
                    }
                }

                // Aguardar antes da próxima poll se não houver mensagens
                if (!messages.Any())
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in OCR Worker main loop");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }

        logger.LogInformation("OCR Worker stopped at: {time}", DateTimeOffset.Now);
    }
}

