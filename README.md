# ExpenseManager.Microservices

Arquitetura de microsserviços para validação de propagação de tracing distribuído com OpenTelemetry. Este projeto demonstra a propagação de contexto de trace através de múltiplos serviços com processamento sequencial e paralelo.

## Arquitetura

### Visão Geral do Fluxo de Aprovação

```mermaid
flowchart TB
    subgraph "1️⃣ Submissão"
        A[POST /api/expenses] --> B[Valida dados básicos]
        B --> C[Persiste no PostgreSQL]
        C --> D[Publica: ExpenseSubmitted]
    end

    subgraph "2️⃣ Processamento Paralelo"
        D --> E[Validation Worker]
        D --> F[Risk Analysis Worker]
        D --> G[Status Notifier Worker]
        
        E --> |Valida regras de negócio| H[expense.validated]
        F --> |Calcula score de risco| I[expense.risk-analyzed]
        G --> |Notifica: Em análise| J[Status atualizado]
    end

    subgraph "3️⃣ Decisão Sequencial"
        H --> K[Approval Decision Worker]
        I --> K
        K --> |Consolida e decide| L[expense.approved]
    end

    subgraph "4️⃣ Pós-Aprovação Sequencial"
        L --> M[Post-Approval Worker]
        M --> |Atualiza status| N[expense.finalized]
        M --> |Registra auditoria| N
    end

    subgraph "5️⃣ Finalização Paralela"
        N --> O[Payment Processor Worker]
        N --> P[Status Notifier Worker]
        N --> Q[Analytics Aggregator Worker]
        
        O --> |Agenda pagamento| R[Pagamento agendado]
        P --> |Notifica aprovação| S[Notificação enviada]
        Q --> |Atualiza métricas| T[Dashboard atualizado]
    end
```

### Fluxo de Despesa com Recibo (OCR)

O endpoint `POST /api/expenses/with-receipt` adiciona verificação automática de recibos via OCR utilizando serviços AWS.

```mermaid
flowchart TB
    subgraph "1️⃣ Submissão com Recibo"
        A[POST /api/expenses/with-receipt] --> B{Recibo anexado?}
        B --> |Sim| C[Valida arquivo]
        B --> |Não| D[Fluxo padrão]
        C --> E[Upload para S3]
        E --> F[Persiste no PostgreSQL]
        F --> G[Publica no SQS]
        F --> H[Publica: ExpenseSubmitted]
    end

    subgraph "2️⃣ Processamento OCR - AWS"
        G --> I[OCR Worker]
        I --> J[Download do S3]
        J --> K[AWS Textract]
        K --> L[Extrai: valor, data, vendor]
        L --> M[Salva no DynamoDB]
        M --> N[Publica: ocr.completed]
    end

    subgraph "3️⃣ Verificação"
        N --> O[Verification Worker]
        O --> P[Busca despesa no PostgreSQL]
        O --> Q[Busca OCR no DynamoDB]
        P --> R{Compara dados}
        Q --> R
        R --> |Match| S[IsVerified = true]
        R --> |Mismatch| T[IsVerified = false]
        S --> U[Atualiza PostgreSQL]
        T --> U
    end

    subgraph "2️⃣ Fluxo Paralelo de Aprovação"
        H --> V[Validation Worker]
        H --> W[Risk Worker]
        H --> X[Status Notifier]
    end

    style I fill:#FF9900,color:#000
    style K fill:#FF9900,color:#000
    style M fill:#FF9900,color:#000
```

#### Detalhes do Endpoint with-receipt

| Aspecto | Descrição |
|---------|-----------|
| **Método** | `POST` |
| **Path** | `/api/expenses/with-receipt` |
| **Content-Type** | `multipart/form-data` |
| **Campos obrigatórios** | `UserId`, `Amount`, `Category` |
| **Campo opcional** | `receipt` (arquivo de imagem/PDF) |
| **Formatos aceitos** | `image/jpeg`, `image/png`, `application/pdf` |
| **Tamanho máximo** | 5 MB |

#### Regras de Verificação OCR

- **Tolerância de valor**: 5% de diferença permitida entre valor declarado e extraído
- **Tolerância de data**: 1 dia de diferença permitida
- **Confiança mínima**: Registrada no resultado, sem threshold bloqueante

### Microsserviços

#### 1. Submission API (ExpenseManager.SubmissionApi)
- **Porta**: 5001
- **Responsabilidade**: Receber requisição de despesa, validar formato, persistir e publicar evento
- **Tecnologia**: ASP.NET Core Web API
- **Endpoints**:
  - `POST /api/expenses` → Submeter nova despesa (JSON)
  - `POST /api/expenses/with-receipt` → Submeter despesa com recibo (multipart/form-data)
  - `GET /api/expenses/{id}` → Consultar despesa

#### 2. Validation Worker (ExpenseManager.ValidationWorker)
- **Responsabilidade**: Validar regras de negócio (categoria válida, valor dentro do range)
- **Consome**: Fila `expense.submitted`
- **Publica**: Fila `expense.validated`
- **Regras**:
  - Categoria válida: Food, Transport, Office, Other
  - Valor entre 1 e 10.000

#### 3. Risk Analysis Worker (ExpenseManager.RiskWorker)
- **Responsabilidade**: Calcular score de risco baseado no valor
- **Consome**: Fila `expense.submitted`
- **Publica**: Fila `expense.risk-analyzed`
- **Lógica**:
  - < R$ 100 = LOW (score: 10)
  - R$ 100-1000 = MEDIUM (score: 50)
  - > R$ 1000 = HIGH (score: 90)

#### 4. Status Notifier Worker (ExpenseManager.StatusNotifierWorker)
- **Responsabilidade**: Notificar usuário sobre mudanças de status (simula envio de email)
- **Consome**: Filas `expense.submitted` e `expense.approved`
- **Não publica eventos**

#### 5. Approval Decision Worker (ExpenseManager.ApprovalWorker)
- **Responsabilidade**: Consolidar resultados e tomar decisão de aprovação automática
- **Consome**: Filas `expense.validated` e `expense.risk-analyzed`
- **Publica**: Fila `expense.approved`
- **Regra de decisão**: Aprova se `IsValid=true` E `RiskScore < 80`

#### 6. Post-Approval Worker (ExpenseManager.PostApprovalWorker)
- **Responsabilidade**: Processar aprovação (atualizar status, registrar auditoria)
- **Consome**: Fila `expense.approved`
- **Publica**: Fila `expense.finalized`

#### 7. Payment Processor Worker (ExpenseManager.PaymentWorker)
- **Responsabilidade**: Agendar pagamento (simulado)
- **Consome**: Fila `expense.finalized`
- **Delay simulado**: 200ms

#### 8. Analytics Aggregator Worker (ExpenseManager.AnalyticsWorker)
- **Responsabilidade**: Agregar métricas (contador in-memory)
- **Consome**: Fila `expense.finalized.analytics`
- **Delay simulado**: 150ms

## Eventos e Filas RabbitMQ

### Exchange
- **Nome**: `expense.events`
- **Tipo**: topic
- **Durable**: true

### Filas e Routing Keys

| Fila | Routing Key | Publicado por | Consumido por |
|------|-------------|---------------|---------------|
| `expense.submitted` | `expense.submitted` | Submission API | Validation, Risk Workers |
| `expense.submitted.notifications` | `expense.submitted` | Submission API | Status Notifier |
| `expense.validated` | `expense.validated` | Validation Worker | Approval Worker |
| `expense.risk-analyzed` | `expense.risk-analyzed` | Risk Worker | Approval Worker |
| `expense.approved` | `expense.approved` | Approval Worker | Status Notifier |
| `expense.approved.postprocessing` | `expense.approved` | Approval Worker | Post-Approval Worker |
| `expense.finalized` | `expense.finalized` | Post-Approval Worker | Payment Worker |
| `expense.finalized.analytics` | `expense.finalized` | Post-Approval Worker | Analytics Worker |

## Propagação de Trace Context

### Como Funciona

1. **Submission API** cria o trace root ao receber requisição HTTP
2. Ao publicar evento no RabbitMQ, extrai o trace context usando `TraceContextPropagation.ExtractTraceContext()`
3. O trace context é serializado no campo `TraceContext` do evento
4. Cada consumer injeta o trace context usando `TraceContextPropagation.InjectTraceContext()`
5. Child spans são criados automaticamente com o parent correto

### Estrutura de Trace Esperada

```
Trace: 7f4c6d2e3a1b8c9d (root)
│
├─ Span 1: POST /api/expenses [Submission API]
│  └─ Span 1.1: SaveExpense [Database]
│  └─ Span 1.2: PublishExpenseSubmitted [RabbitMQ]
│
├──┬─ Span 2a: ValidateExpense [Validation Worker] ◄─── PARALELO
│  │  └─ Span 2a.1: ValidateCategory
│  │  └─ Span 2a.2: ValidateAmount
│  │
│  ├─ Span 2b: AnalyzeRisk [Risk Worker] ◄─── PARALELO
│  │  └─ Span 2b.1: QueryUserHistory
│  │  └─ Span 2b.2: CalculateRiskScore
│  │
│  └─ Span 2c: NotifySubmission [Status Notifier] ◄─── PARALELO
│     └─ Span 2c.1: SendEmail
│
├─ Span 3: MakeDecision [Approval Worker] ◄─── SEQUENCIAL
│  └─ Span 3.1: ReceiveValidation
│  └─ Span 3.2: ReceiveRiskAnalysis
│  └─ Span 3.3: EvaluateResults
│
├─ Span 4: ProcessApproval [Post-Approval Worker] ◄─── SEQUENCIAL
│  └─ Span 4.1: UpdateExpenseStatus
│  └─ Span 4.2: RegisterAudit
│
└──┬─ Span 5a: SchedulePayment [Payment Worker] ◄─── PARALELO
   │  └─ Span 5a.1: CallPaymentAPI
   │
   ├─ Span 5b: NotifyApproval [Status Notifier] ◄─── PARALELO
   │  └─ Span 5b.1: SendEmail
   │
   └─ Span 5c: AggregateMetrics [Analytics Worker] ◄─── PARALELO
      └─ Span 5c.1: UpdateDashboard
```

### Attributes de Trace

Cada span possui tags relevantes para análise:

| Service | Attributes |
|---------|-----------|
| Submission API | `expense.id`, `expense.amount`, `expense.category` |
| Validation Worker | `expense.id`, `validation.result`, `validation.errors_count` |
| Risk Worker | `expense.id`, `risk.score`, `risk.level` |
| Approval Worker | `expense.id`, `decision.approved`, `decision.reason` |
| Post-Approval Worker | `expense.id`, `expense.status` |
| Payment Worker | `expense.id`, `payment.status`, `payment.id` |
| Analytics Worker | `expense.id`, `metrics.total_count`, `metrics.total_amount` |

## Como Executar

### Pré-requisitos

1. Docker e Docker Compose instalados
2. .NET 8.0 SDK instalado (para desenvolvimento local)
3. Stack de observabilidade rodando (Grafana, Tempo, Loki, Mimir, OpenTelemetry Collector)

### Passo 1: Criar Network Docker

O stack de microsserviços usa a network `expense-network` que deve estar compartilhada com o stack de observabilidade existente:

```powershell
docker network create expense-network
```

### Passo 2: Subir Stack de Observabilidade

No diretório principal do ExpenseManager:

```powershell
docker-compose up -d
```

Isso inicia:
- Grafana (porta 3000)
- Tempo (traces)
- Loki (logs)
- Mimir (métricas)
- OpenTelemetry Collector (porta 4317)

### Passo 3: Subir Microsserviços

No diretório ExpenseManager.Microservices:

```powershell
cd A:\source\personal\tcc\ExpenseManager.Microservices

# Build e start de todos os serviços
docker-compose -f docker-compose.yml up --build -d
```

### Passo 4: Inicializar Banco de Dados PostgreSQL (Opcional)

Os serviços criam automaticamente a estrutura do banco na primeira execução usando `EnsureCreated()`. Porém, você pode inicializar manualmente com dados de exemplo:

**Windows (PowerShell)**:
```powershell
.\Scripts\init-postgres.ps1
```

**Opções disponíveis**:
```powershell
# Reset completo (apaga e recria)
.\Scripts\init-postgres.ps1 -Reset

# Sem dados de exemplo
.\Scripts\init-postgres.ps1 -SkipSampleData

# Com verificação detalhada
.\Scripts\init-postgres.ps1 -Verify
```

**Manualmente via Docker**:
```powershell
docker exec -it microservices-postgres psql -U postgres -d ExpenseManager
```

Veja mais detalhes em [Scripts/README_DATABASE.md](Scripts/README_DATABASE.md)

### Passo 5: Configurar Filas RabbitMQ

Após os serviços subirem, execute o script de configuração:

**Linux/Mac**:
```bash
chmod +x Scripts/rabbitmq-setup.sh
./Scripts/rabbitmq-setup.sh
```

**Windows (PowerShell)**:
```powershell
# Executar manualmente via RabbitMQ Management UI
# ou usar curl no WSL/Git Bash
```

### Passo 6: Executar Testes

#### Teste de Fluxo Completo

```powershell
.\Scripts\test-metrics.ps1 -ExpenseCount 10000
```

Este script:
- Submete n despesas com cenários diferentes
- Aguarda processamento
- Fornece instruções para visualização no Grafana

#### Teste de Correlação de trace

```powershell
.\Scripts\Get-TraceCorrelation.ps1 692e2c340becd0c70aef6a41fbd0ad3f
```

Este script:
- Verifica se o tracings está corretamente propagado

## Visualização no Grafana

### Acessar Grafana

URL: http://localhost:3000

### Queries TraceQL Úteis

#### Buscar trace por ExpenseId

```traceql
{ .expense.id = "guid-da-despesa" }
```

#### Buscar traces de um serviço específico

```traceql
{ .service.name = "ExpenseManager.ValidationWorker" }
```

#### Buscar traces com erro

```traceql
{ status = error }
```

#### Buscar traces com duração > 2s

```traceql
{ duration > 2s }
```

#### Buscar traces de despesas aprovadas

```traceql
{ .decision.approved = true }
```

#### Buscar traces com risco alto

```traceql
{ .risk.level = "HIGH" }
```

### Dashboard Recomendado

Crie um dashboard com os seguintes painéis:

1. **Taxa de Aprovação**: 
   - Métrica: `count(.decision.approved = true) / count(.decision.approved)`

2. **Duração por Serviço**:
   - Métrica: `duration by .service.name`

3. **Distribuição de Risco**:
   - Métrica: `count by .risk.level`

4. **Erros por Serviço**:
   - Métrica: `count(status = error) by .service.name`

## Monitoramento

### Verificar Logs

```powershell
# Logs de todos os serviços
docker-compose -f docker-compose.microservices.yml logs -f

# Logs de um serviço específico
docker-compose -f docker-compose.microservices.yml logs -f submission-api
docker-compose -f docker-compose.microservices.yml logs -f validation-worker
docker-compose -f docker-compose.microservices.yml logs -f approval-api
```

### Verificar RabbitMQ

URL: http://localhost:15672
- **Usuário**: guest
- **Senha**: guest

Verifique:
- Queues → Quantas mensagens estão pendentes
- Exchanges → Bindings configurados
- Connections → Serviços conectados

### Verificar PostgreSQL

**Acessar psql interativo**:
```powershell
docker exec -it microservices-postgres psql -U postgres -d ExpenseManager
```

**Queries úteis**:
```sql
-- Listar últimas despesas
SELECT "Id", "UserId", "Amount", "Category", "Status", "SubmittedAt" 
FROM "Expenses" 
ORDER BY "SubmittedAt" DESC 
LIMIT 10;

-- Estatísticas por status
SELECT "Status", COUNT(*) as "Total", SUM("Amount") as "TotalAmount"
FROM "Expenses" 
GROUP BY "Status";

-- Despesas aprovadas hoje
SELECT * FROM "Expenses" 
WHERE "ApprovedAt" >= CURRENT_DATE;

-- Tempo médio de aprovação
SELECT 
    AVG(EXTRACT(EPOCH FROM ("ApprovedAt" - "SubmittedAt"))/60) as "MinutosAteAprovacao"
FROM "Expenses" 
WHERE "ApprovedAt" IS NOT NULL;
```

**Verificar estrutura**:
```powershell
docker exec microservices-postgres psql -U postgres -d ExpenseManager -c "\d \"Expenses\""
```

**Connection String**:
- Interno (containers): `Host=postgres-microservices;Database=ExpenseManager;Username=postgres;Password=postgres`
- Externo: `Host=localhost;Port=5433;Database=ExpenseManager;Username=postgres;Password=postgres`

## Estrutura de Diretórios

```
ExpenseManager.Microservices/
├── Shared/
│   └── ExpenseManager.Messaging/          # Biblioteca compartilhada
│       ├── Events/                        # Classes de eventos
│       ├── TraceContext/                  # Propagação de trace
│       ├── RabbitMq/                      # Publisher/Consumer
│       └── OpenTelemetry/                 # Configuração OTel
│
├── Services/
│   ├── ExpenseManager.SubmissionApi/      # API de submissão
│   ├── ExpenseManager.ValidationWorker/   # Worker de validação
│   ├── ExpenseManager.RiskWorker/         # Worker de risco
│   ├── ExpenseManager.StatusNotifierWorker/ # Worker de notificação
│   ├── ExpenseManager.ApprovalApi/        # API de aprovação
│   ├── ExpenseManager.PostApprovalApi/    # API pós-aprovação
│   ├── ExpenseManager.PaymentWorker/      # Worker de pagamento
│   └── ExpenseManager.AnalyticsWorker/    # Worker de analytics
│
├── Scripts/
│   ├── rabbitmq-setup.sh                  # Configuração RabbitMQ
│   ├── test-flow.ps1                      # Teste de fluxo
│   └── test-parallel.ps1                  # Teste paralelo
│
├── docker-compose.microservices.yml       # Orquestração Docker
├── ExpenseManager.Microservices.sln       # Solution .NET
└── README.md                              # Este arquivo
```

## Troubleshooting

### Serviços não conseguem se conectar

1. Verificar se a network existe:
```powershell
docker network ls | grep expense-network
```

2. Verificar se RabbitMQ está saudável:
```powershell
docker-compose -f docker-compose.microservices.yml ps
```

### Traces não aparecem no Grafana

1. Verificar se OpenTelemetry Collector está rodando:
```powershell
docker ps | grep otel-collector
```

2. Verificar logs do collector:
```powershell
docker logs expense-collector
```

3. Verificar configuração OTLP nos serviços (deve ser `http://otel-collector:4317`)

### Mensagens ficam presas nas filas

1. Verificar se workers estão rodando:
```powershell
docker-compose -f docker-compose.microservices.yml ps
```

2. Verificar logs dos workers para erros
3. Verificar Dead Letter Queues no RabbitMQ

### Erro de conexão com PostgreSQL

1. Verificar se PostgreSQL está rodando:
```powershell
docker-compose -f docker-compose.microservices.yml ps postgres-microservices
```

2. Verificar connection string nos serviços
3. Verificar se database foi criada automaticamente

## Simplificações Implementadas

Para focar em telemetria, as seguintes simplificações foram feitas:

1. **Persistência mínima**: Apenas tabelas `Expenses` simples
2. **Validações simples**: Regras de negócio básicas
3. **Decisões automáticas**: Sem workflow manual
4. **Notificações simuladas**: Apenas logs, sem envio real de emails
5. **Métricas in-memory**: Sem persistência de analytics
6. **Sem autenticação**: Endpoints abertos para testes
7. **Sem retry policies complexas**: RabbitMQ básico com ACK/NACK
8. **Configuração hardcoded**: Mínimo de arquivos de configuração

## Referências

- [OpenTelemetry .NET](https://opentelemetry.io/docs/instrumentation/net/)
- [Grafana Tempo](https://grafana.com/docs/tempo/latest/)
- [RabbitMQ](https://www.rabbitmq.com/documentation.html)
- [TraceQL](https://grafana.com/docs/tempo/latest/traceql/)

