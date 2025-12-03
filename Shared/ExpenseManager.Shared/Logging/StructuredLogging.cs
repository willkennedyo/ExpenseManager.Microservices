using Microsoft.Extensions.Logging;

namespace ExpenseManager.Shared.Logging;

public static partial class StructuredLogging
{
    // Expense Submission
    public static void LogExpenseSubmitted(
        this ILogger logger, Guid expenseId, string userId, decimal amount, string category)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "1001" }))
        {
            logger.LogInformation(
                new EventId(1001, "ExpenseSubmitted"),
                "Despesa submetida: ExpenseId={ExpenseId}, UserId={UserId}, Amount={Amount}, Category={Category}",
                expenseId, userId, amount, category);
        }
    }
    
    // Expense Validation
    public static void LogExpenseValidated(
        this ILogger logger, Guid expenseId, bool isValid, int errorCount)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "1002" }))
        {
            logger.LogInformation(
                new EventId(1002, "ExpenseValidated"),
                "Despesa validada: ExpenseId={ExpenseId}, IsValid={IsValid}, ErrorCount={ErrorCount}",
                expenseId, isValid, errorCount);
        }
    }
    
    public static void LogExpenseValidationErrors(
        this ILogger logger, Guid expenseId, string errors)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "1003" }))
        {
            logger.LogWarning(
                new EventId(1003, "ExpenseValidationErrors"),
                "Despesa com erros de validação: ExpenseId={ExpenseId}, Errors={Errors}",
                expenseId, errors);
        }
    }
    
    // Risk Analysis
    public static void LogRiskAnalysisStarted(
        this ILogger logger, Guid expenseId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "2001" }))
        {
            logger.LogInformation(
                new EventId(2001, "RiskAnalysisStarted"),
                "Análise de risco iniciada: ExpenseId={ExpenseId}",
                expenseId);
        }
    }
    
    public static void LogRiskAnalysisCompleted(
        this ILogger logger, Guid expenseId, int score, string level)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "2002" }))
        {
            logger.LogInformation(
                new EventId(2002, "RiskAnalysisCompleted"),
                "Análise de risco concluída: ExpenseId={ExpenseId}, Score={Score}, Level={Level}",
                expenseId, score, level);
        }
    }
    
    public static void LogHighRiskDetected(
        this ILogger logger, Guid expenseId, int score)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "2003" }))
        {
            logger.LogWarning(
                new EventId(2003, "HighRiskDetected"),
                "Alto risco detectado: ExpenseId={ExpenseId}, Score={Score}",
                expenseId, score);
        }
    }
    
    // Approval Decision
    public static void LogApprovalDecision(
        this ILogger logger, Guid expenseId, bool approved, string reason)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "3001" }))
        {
            logger.LogInformation(
                new EventId(3001, "ApprovalDecision"),
                "Decisão de aprovação: ExpenseId={ExpenseId}, Approved={Approved}, Reason={Reason}",
                expenseId, approved, reason);
        }
    }
    
    public static void LogAwaitingDecision(
        this ILogger logger, Guid expenseId, bool hasValidation, bool hasRisk)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "3002" }))
        {
            logger.LogInformation(
                new EventId(3002, "AwaitingDecision"),
                "Aguardando resultados para decisão: ExpenseId={ExpenseId}, HasValidation={HasValidation}, HasRisk={HasRisk}",
                expenseId, hasValidation, hasRisk);
        }
    }
    
    // Notifications
    public static void LogNotificationSent(
        this ILogger logger, Guid expenseId, string userId, string type, bool success)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "4001" }))
        {
            logger.LogInformation(
                new EventId(4001, "NotificationSent"),
                "Notificação enviada: ExpenseId={ExpenseId}, UserId={UserId}, Type={Type}, Success={Success}",
                expenseId, userId, type, success);
        }
    }
    
    public static void LogNotificationFailed(
        this ILogger logger, Guid expenseId, string userId, string type, string error)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "4002" }))
        {
            logger.LogError(
                new EventId(4002, "NotificationFailed"),
                "Falha ao enviar notificação: ExpenseId={ExpenseId}, UserId={UserId}, Type={Type}, Error={Error}",
                expenseId, userId, type, error);
        }
    }
    
    // Payment Processing
    public static void LogPaymentStarted(
        this ILogger logger, Guid expenseId, decimal amount)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "5001" }))
        {
            logger.LogInformation(
                new EventId(5001, "PaymentStarted"),
                "Pagamento iniciado: ExpenseId={ExpenseId}, Amount={Amount}",
                expenseId, amount);
        }
    }
    
    public static void LogPaymentProcessed(
        this ILogger logger, Guid expenseId, bool success, string? transactionId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "5002" }))
        {
            logger.LogInformation(
                new EventId(5002, "PaymentProcessed"),
                "Pagamento processado: ExpenseId={ExpenseId}, Success={Success}, TransactionId={TransactionId}",
                expenseId, success, transactionId ?? "null");
        }
    }
    
    public static void LogPaymentFailed(
        this ILogger logger, Guid expenseId, string error)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "5003" }))
        {
            logger.LogError(
                new EventId(5003, "PaymentFailed"),
                "Falha no pagamento: ExpenseId={ExpenseId}, Error={Error}",
                expenseId, error);
        }
    }
    
    // Analytics
    public static void LogAnalyticsEventProcessed(
        this ILogger logger, Guid expenseId, string eventType)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "6001" }))
        {
            logger.LogInformation(
                new EventId(6001, "AnalyticsEventProcessed"),
                "Evento de analytics processado: ExpenseId={ExpenseId}, EventType={EventType}",
                expenseId, eventType);
        }
    }
    
    public static void LogAnalyticsAggregation(
        this ILogger logger, string period, int expenseCount, decimal totalAmount)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "6002" }))
        {
            logger.LogInformation(
                new EventId(6002, "AnalyticsAggregation"),
                "Agregação de analytics concluída: Period={Period}, ExpenseCount={ExpenseCount}, TotalAmount={TotalAmount}",
                period, expenseCount, totalAmount);
        }
    }
    
    // Post-Approval
    public static void LogPostApprovalStarted(
        this ILogger logger, Guid expenseId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "7001" }))
        {
            logger.LogInformation(
                new EventId(7001, "PostApprovalStarted"),
                "Pós-aprovação iniciada: ExpenseId={ExpenseId}",
                expenseId);
        }
    }
    
    public static void LogPostApprovalCompleted(
        this ILogger logger, Guid expenseId, string status)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "7002" }))
        {
            logger.LogInformation(
                new EventId(7002, "PostApprovalCompleted"),
                "Pós-aprovação concluída: ExpenseId={ExpenseId}, Status={Status}",
                expenseId, status);
        }
    }
    
    // Message Processing
    public static void LogMessageReceived(
        this ILogger logger, string queue, string messageId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "8001" }))
        {
            logger.LogDebug(
                new EventId(8001, "MessageReceived"),
                "Mensagem recebida: Queue={Queue}, MessageId={MessageId}",
                queue, messageId);
        }
    }
    
    public static void LogMessagePublished(
        this ILogger logger, string exchange, string routingKey, string messageId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "8002" }))
        {
            logger.LogDebug(
                new EventId(8002, "MessagePublished"),
                "Mensagem publicada: Exchange={Exchange}, RoutingKey={RoutingKey}, MessageId={MessageId}",
                exchange, routingKey, messageId);
        }
    }
    
    // Errors
    public static void LogExpenseProcessingError(
        this ILogger logger, Guid expenseId, string error, Exception? exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "9001" }))
        {
            logger.LogError(
                new EventId(9001, "ExpenseProcessingError"),
                exception,
                "Erro ao processar despesa: ExpenseId={ExpenseId}, Error={Error}",
                expenseId, error);
        }
    }
    
    public static void LogMessageProcessingError(
        this ILogger logger, string queue, string error, Exception? exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "9002" }))
        {
            logger.LogError(
                new EventId(9002, "MessageProcessingError"),
                exception,
                "Erro ao processar mensagem: Queue={Queue}, Error={Error}",
                queue, error);
        }
    }
    
    // Worker Lifecycle (EventId 10001-10099)
    public static void LogWorkerStarted(
        this ILogger logger, string workerName)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "10001" }))
        {
            logger.LogInformation(
                new EventId(10001, "WorkerStarted"),
                "Worker iniciado: Name={WorkerName}",
                workerName);
        }
    }
    
    public static void LogWorkerProcessingStarted(
        this ILogger logger, Guid expenseId, string workerName)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "10002" }))
        {
            logger.LogInformation(
                new EventId(10002, "WorkerProcessingStarted"),
                "Worker processando: ExpenseId={ExpenseId}, Worker={WorkerName}",
                expenseId, workerName);
        }
    }
    
    public static void LogWorkerReceivedData(
        this ILogger logger, Guid expenseId, string dataType, string additionalInfo)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "10003" }))
        {
            logger.LogInformation(
                new EventId(10003, "WorkerReceivedData"),
                "Worker recebeu dados: ExpenseId={ExpenseId}, DataType={DataType}, Info={Info}",
                expenseId, dataType, additionalInfo);
        }
    }
    
    // AWS S3 Operations (EventId 11001-11099)
    public static void LogS3UploadCompleted(
        this ILogger logger, Guid expenseId, string s3Key, long fileSize)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "11001" }))
        {
            logger.LogInformation(
                new EventId(11001, "S3UploadCompleted"),
                "Upload para S3 concluído: ExpenseId={ExpenseId}, S3Key={S3Key}, Size={Size}",
                expenseId, s3Key, fileSize);
        }
    }
    
    public static void LogS3UploadFailed(
        this ILogger logger, Guid expenseId, string errorCode, Exception exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "11002" }))
        {
            logger.LogError(
                new EventId(11002, "S3UploadFailed"),
                exception,
                "Falha ao fazer upload para S3: ExpenseId={ExpenseId}, ErrorCode={ErrorCode}",
                expenseId, errorCode);
        }
    }
    
    public static void LogS3DownloadCompleted(
        this ILogger logger, string s3Key, long fileSize)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "11003" }))
        {
            logger.LogInformation(
                new EventId(11003, "S3DownloadCompleted"),
                "Download do S3 concluído: S3Key={S3Key}, Size={Size}",
                s3Key, fileSize);
        }
    }
    
    public static void LogS3DownloadFailed(
        this ILogger logger, string s3Key, string errorCode, Exception exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "11004" }))
        {
            logger.LogError(
                new EventId(11004, "S3DownloadFailed"),
                exception,
                "Falha ao fazer download do S3: S3Key={S3Key}, ErrorCode={ErrorCode}",
                s3Key, errorCode);
        }
    }
    
    // AWS SQS Operations (EventId 12001-12099)
    public static void LogSqsMessagesReceived(
        this ILogger logger, int messageCount, string queueUrl)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12001" }))
        {
            logger.LogInformation(
                new EventId(12001, "SqsMessagesReceived"),
                "Mensagens recebidas do SQS: Count={MessageCount}, Queue={QueueUrl}",
                messageCount, queueUrl);
        }
    }
    
    public static void LogSqsMessageDeleted(
        this ILogger logger, string messageId, string queueUrl)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12002" }))
        {
            logger.LogInformation(
                new EventId(12002, "SqsMessageDeleted"),
                "Mensagem deletada do SQS: MessageId={MessageId}, Queue={QueueUrl}",
                messageId, queueUrl);
        }
    }
    
    public static void LogSqsMessagePublished(
        this ILogger logger, string messageId, string queueUrl, string messageType)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12003" }))
        {
            logger.LogInformation(
                new EventId(12003, "SqsMessagePublished"),
                "Mensagem publicada no SQS: MessageId={MessageId}, Queue={QueueUrl}, Type={MessageType}",
                messageId, queueUrl, messageType);
        }
    }
    
    public static void LogSqsReceiveFailed(
        this ILogger logger, string queueUrl, Exception exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12004" }))
        {
            logger.LogError(
                new EventId(12004, "SqsReceiveFailed"),
                exception,
                "Falha ao receber mensagens do SQS: Queue={QueueUrl}",
                queueUrl);
        }
    }
    
    public static void LogSqsDeleteFailed(
        this ILogger logger, string messageId, string queueUrl, Exception exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12005" }))
        {
            logger.LogError(
                new EventId(12005, "SqsDeleteFailed"),
                exception,
                "Falha ao deletar mensagem do SQS: MessageId={MessageId}, Queue={QueueUrl}",
                messageId, queueUrl);
        }
    }
    
    public static void LogSqsPublishFailed(
        this ILogger logger, string queueUrl, string errorCode, Exception exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12006" }))
        {
            logger.LogError(
                new EventId(12006, "SqsPublishFailed"),
                exception,
                "Falha ao publicar mensagem no SQS: Queue={QueueUrl}, ErrorCode={ErrorCode}",
                queueUrl, errorCode);
        }
    }
    
    public static void LogSqsTraceContextExtracted(
        this ILogger logger, string key, string value)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12007" }))
        {
            logger.LogInformation(
                new EventId(12007, "SqsTraceContextExtracted"),
                "Atributo de trace extraído: Key={Key}, Value={Value}",
                key, value);
        }
    }
    
    public static void LogSqsNoTraceContext(
        this ILogger logger)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12008" }))
        {
            logger.LogWarning(
                new EventId(12008, "SqsNoTraceContext"),
                "Nenhum contexto de trace encontrado na mensagem SQS");
        }
    }
    
    public static void LogSqsTraceParentFound(
        this ILogger logger, string traceParent)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12009" }))
        {
            logger.LogInformation(
                new EventId(12009, "SqsTraceParentFound"),
                "Traceparent encontrado: TraceParent={TraceParent}",
                traceParent);
        }
    }
    
    public static void LogSqsNoTraceParent(
        this ILogger logger, string messageId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12010" }))
        {
            logger.LogWarning(
                new EventId(12010, "SqsNoTraceParent"),
                "Nenhum traceparent encontrado na mensagem: MessageId={MessageId}",
                messageId);
        }
    }
    
    public static void LogSqsInvalidTraceParent(
        this ILogger logger, string traceParent)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12011" }))
        {
            logger.LogWarning(
                new EventId(12011, "SqsInvalidTraceParent"),
                "Formato de traceparent inválido: TraceParent={TraceParent}",
                traceParent);
        }
    }
    
    public static void LogSqsTraceParentParseFailed(
        this ILogger logger, string traceParent, Exception exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12012" }))
        {
            logger.LogError(
                new EventId(12012, "SqsTraceParentParseFailed"),
                exception,
                "Falha ao parsear traceparent: TraceParent={TraceParent}",
                traceParent);
        }
    }
    
    public static void LogSqsTraceLinked(
        this ILogger logger, string newTraceId, string producerTraceId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12013" }))
        {
            logger.LogInformation(
                new EventId(12013, "SqsTraceLinked"),
                "Trace criado com link: NewTrace={NewTraceId}, LinkedToProducerTrace={ProducerTraceId}",
                newTraceId, producerTraceId);
        }
    }
    
    public static void LogSqsMessageAttributeExtracted(
        this ILogger logger, string key, string dataType, string value)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12014" }))
        {
            logger.LogDebug(
                new EventId(12014, "SqsMessageAttributeExtracted"),
                "Atributo de mensagem: Key={Key}, DataType={DataType}, Value={Value}",
                key, dataType, value);
        }
    }
    
    public static void LogSqsPreparingTraceLink(
        this ILogger logger, string producerTraceId, string producerSpanId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12015" }))
        {
            logger.LogInformation(
                new EventId(12015, "SqsPreparingTraceLink"),
                "Preparando para criar activity com link: ProducerTrace={ProducerTraceId}, ProducerSpan={ProducerSpanId}",
                producerTraceId, producerSpanId);
        }
    }
    
    public static void LogSqsTraceContextDebug(
        this ILogger logger, int attributeCount)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12016" }))
        {
            logger.LogDebug(
                new EventId(12016, "SqsTraceContextDebug"),
                "Extraindo contexto de trace da mensagem SQS: Total attributes={Count}",
                attributeCount);
        }
    }
    
    public static void LogSqsAvailableAttributes(
        this ILogger logger, string attributes)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12017" }))
        {
            logger.LogDebug(
                new EventId(12017, "SqsAvailableAttributes"),
                "Atributos disponíveis: Attributes={Attributes}",
                attributes);
        }
    }
    
    public static void LogSqsMessageDeserializationFailed(
        this ILogger logger, string messageId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "12018" }))
        {
            logger.LogWarning(
                new EventId(12018, "SqsMessageDeserializationFailed"),
                "Falha ao desserializar mensagem SQS: MessageId={MessageId}",
                messageId);
        }
    }
    
    // AWS DynamoDB Operations (EventId 13001-13099)
    public static void LogDynamoDbSaveCompleted(
        this ILogger logger, Guid expenseId, string tableName)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "13001" }))
        {
            logger.LogInformation(
                new EventId(13001, "DynamoDbSaveCompleted"),
                "Dados salvos no DynamoDB: ExpenseId={ExpenseId}, Table={TableName}",
                expenseId, tableName);
        }
    }
    
    public static void LogDynamoDbSaveFailed(
        this ILogger logger, Guid expenseId, string errorCode, Exception exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "13002" }))
        {
            logger.LogError(
                new EventId(13002, "DynamoDbSaveFailed"),
                exception,
                "Falha ao salvar no DynamoDB: ExpenseId={ExpenseId}, ErrorCode={ErrorCode}",
                expenseId, errorCode);
        }
    }
    
    public static void LogDynamoDbRetrieveCompleted(
        this ILogger logger, Guid expenseId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "13003" }))
        {
            logger.LogInformation(
                new EventId(13003, "DynamoDbRetrieveCompleted"),
                "Dados recuperados do DynamoDB: ExpenseId={ExpenseId}",
                expenseId);
        }
    }
    
    public static void LogDynamoDbRetrieveNotFound(
        this ILogger logger, Guid expenseId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "13004" }))
        {
            logger.LogWarning(
                new EventId(13004, "DynamoDbRetrieveNotFound"),
                "Resultado OCR não encontrado no DynamoDB: ExpenseId={ExpenseId}",
                expenseId);
        }
    }
    
    public static void LogDynamoDbRetrieveFailed(
        this ILogger logger, Guid expenseId, string errorCode, Exception exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "13005" }))
        {
            logger.LogError(
                new EventId(13005, "DynamoDbRetrieveFailed"),
                exception,
                "Falha ao recuperar do DynamoDB: ExpenseId={ExpenseId}, ErrorCode={ErrorCode}",
                expenseId, errorCode);
        }
    }
    
    // AWS Textract Operations (EventId 14001-14099)
    public static void LogTextractAnalysisCompleted(
        this ILogger logger, Guid expenseId, decimal amount, double confidence, int fieldsExtracted)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "14001" }))
        {
            logger.LogInformation(
                new EventId(14001, "TextractAnalysisCompleted"),
                "Análise Textract concluída: ExpenseId={ExpenseId}, Amount={Amount}, Confidence={Confidence}, Fields={Fields}",
                expenseId, amount, confidence, fieldsExtracted);
        }
    }
    
    public static void LogTextractAnalysisFailed(
        this ILogger logger, Guid expenseId, string errorCode, Exception exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "14002" }))
        {
            logger.LogError(
                new EventId(14002, "TextractAnalysisFailed"),
                exception,
                "Falha na análise Textract: ExpenseId={ExpenseId}, ErrorCode={ErrorCode}",
                expenseId, errorCode);
        }
    }
    
    // OCR Processing (EventId 15001-15099)
    public static void LogOcrWorkerStarted(
        this ILogger logger, DateTime timestamp)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "15001" }))
        {
            logger.LogInformation(
                new EventId(15001, "OcrWorkerStarted"),
                "OCR Worker iniciado: Time={Time}",
                timestamp);
        }
    }
    
    public static void LogOcrRequestReceived(
        this ILogger logger, Guid expenseId, string s3Key)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "15002" }))
        {
            logger.LogInformation(
                new EventId(15002, "OcrRequestReceived"),
                "Requisição OCR recebida: ExpenseId={ExpenseId}, S3Key={S3Key}",
                expenseId, s3Key);
        }
    }
    
    public static void LogOcrProcessingCompleted(
        this ILogger logger, Guid expenseId, double duration, decimal amount, double confidence)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "15003" }))
        {
            logger.LogInformation(
                new EventId(15003, "OcrProcessingCompleted"),
                "Processamento OCR concluído: ExpenseId={ExpenseId}, Duration={Duration}s, Amount={Amount}, Confidence={Confidence}",
                expenseId, duration, amount, confidence);
        }
    }
    
    public static void LogOcrProcessingFailed(
        this ILogger logger, string messageId, Exception exception)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "15004" }))
        {
            logger.LogError(
                new EventId(15004, "OcrProcessingFailed"),
                exception,
                "Falha ao processar requisição OCR: MessageId={MessageId}",
                messageId);
        }
    }
    
    // Verification Operations (EventId 16001-16099)
    public static void LogVerificationStarted(
        this ILogger logger, Guid expenseId)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "16001" }))
        {
            logger.LogInformation(
                new EventId(16001, "VerificationStarted"),
                "Verificação iniciada: ExpenseId={ExpenseId}",
                expenseId);
        }
    }
    
    public static void LogVerificationCompleted(
        this ILogger logger, Guid expenseId, bool isValid, string result)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "16002" }))
        {
            logger.LogInformation(
                new EventId(16002, "VerificationCompleted"),
                "Verificação concluída: ExpenseId={ExpenseId}, IsValid={IsValid}, Result={Result}",
                expenseId, isValid, result);
        }
    }
    
    public static void LogVerificationMismatchDetected(
        this ILogger logger, Guid expenseId, decimal expectedAmount, decimal ocrAmount, decimal difference)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "16003" }))
        {
            logger.LogWarning(
                new EventId(16003, "VerificationMismatchDetected"),
                "Divergência detectada: ExpenseId={ExpenseId}, Expected={ExpectedAmount}, OCR={OcrAmount}, Difference={Difference}",
                expenseId, expectedAmount, ocrAmount, difference);
        }
    }
    
    public static void LogVerificationInfoLog(
        this ILogger logger, Guid expenseId, string message)
    {
        using (logger.BeginScope(new Dictionary<string, object> { ["EventId"] = "16004" }))
        {
            logger.LogInformation(
                new EventId(16004, "VerificationInfoLog"),
                "Verificação - ExpenseId={ExpenseId}: {Message}",
                expenseId, message);
        }
    }
}

