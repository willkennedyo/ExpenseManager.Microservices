# Sistema de Alertas do ExpenseManager - Laboratório D.3

## Descrição

Implementação completa dos alertas especificados no **Passo 14** do Laboratório D.3 (Análise de Métricas Customizadas e Runtime .NET), utilizando o sistema de Unified Alerting do Grafana.

## Arquivos de Configuração

### 1. `rules.yaml`

Define as regras de alerta (alert rules) organizadas em dois grupos:

- **ExpenseManager Business Metrics**: Alertas relacionados a métricas de negócio
- **ExpenseManager Runtime .NET**: Alertas relacionados a métricas de runtime e infraestrutura

### 2. `alerting.yaml`

Configura o sistema de notificações, incluindo:

- **Contact Points**: Pontos de contato para envio de notificações
- **Notification Policies**: Políticas de agrupamento e frequência de notificações
- **Templates**: Templates personalizados para formatação de mensagens
- **Mute Timings**: Períodos de silêncio (janelas de manutenção)

## Regras de Alerta Implementadas

### Grupo 1: Métricas de Negócio

#### 1. Alta Taxa de Rejeição de Despesas

**UID**: `expense_high_rejection_rate`

**Condição de Disparo**:
```promql
(
  sum(rate(expensemanager_expenses_rejected_total[5m]))
  /
  (sum(rate(expensemanager_expenses_approved_total[5m])) + sum(rate(expensemanager_expenses_rejected_total[5m])))
) * 100 > 20
```

**Threshold**: Taxa de rejeição > 20%

**For**: 5 minutos (dispara após condição persistir por 5 minutos)

**Severidade**: Warning

**Interpretação**: Percentual elevado de rejeições pode indicar problemas com validação de regras de negócio, aumento de despesas fraudulentas ou mudanças nas políticas de aprovação não comunicadas adequadamente aos usuários.

#### 2. Latência Alta na Validação de Despesas

**UID**: `expense_high_validation_latency`

**Condição de Disparo**:
```promql
histogram_quantile(0.95, sum by (le) (rate(expensemanager_validation_duration_seconds_bucket[5m]))) > 0.200
```

**Threshold**: Percentil 95 (P95) > 200ms (0.200 segundos)

**For**: 5 minutos

**Severidade**: Warning

**Interpretação**: Latência elevada na validação pode impactar a experiência do usuário e indicar gargalos no serviço de validação, necessidade de otimização ou aumento de carga sem escalamento adequado.

### Grupo 2: Métricas de Runtime .NET

#### 3. Taxa Elevada de Exceções .NET

**UID**: `dotnet_high_exception_rate`

**Condição de Disparo**:
```promql
sum(rate(process_runtime_dotnet_exceptions_count_total[5m])) > 0.1
```

**Threshold**: > 0.1 exceções/segundo (equivalente a 6 exceções/minuto)

**For**: 3 minutos

**Severidade**: Critical

**Interpretação**: Taxa elevada de exceções indica problemas graves na aplicação, como erros não tratados, problemas de integração com dependências externas ou bugs críticos que requerem investigação imediata através de logs e traces correlacionados.

#### 4. Coletas Frequentes de Garbage Collection Gen2

**UID**: `dotnet_frequent_gen2_gc`

**Condição de Disparo**:
```promql
sum by (service_name) (rate(process_runtime_dotnet_gc_collections_count_total{generation="gen2"}[5m])) > 0.016
```

**Threshold**: > 0.016 coletas/segundo (equivalente a 1 coleta/minuto)

**For**: 5 minutos

**Severidade**: Warning

**Interpretação**: Coletas frequentes de Gen2 indicam alta pressão de memória. Objetos de longa duração estão sendo promovidos para Gen2 com frequência excessiva, o que pode causar pausas longas (stop-the-world) e degradação de performance. Investigar possíveis memory leaks ou alocações desnecessárias de objetos de longa duração.

### Alertas Complementares

Além dos 4 alertas especificados no laboratório, foram implementados 2 alertas adicionais para monitoramento completo:

#### 5. Saturação do Thread Pool .NET

**UID**: `dotnet_threadpool_saturation`

**Condição de Disparo**:
```promql
sum by (service_name) (process_runtime_dotnet_thread_pool_queue_length) > 50
```

**Threshold**: Fila > 50 itens

**For**: 2 minutos

**Severidade**: Warning

**Interpretação**: Fila de trabalho elevada indica que o thread pool não está conseguindo processar tarefas na velocidade necessária, podendo causar timeouts e degradação de performance.

#### 6. Tamanho Elevado do Heap .NET

**UID**: `dotnet_high_heap_size`

**Condição de Disparo**:
```promql
sum by (service_name) (process_runtime_dotnet_gc_heap_size_bytes) > 536870912
```

**Threshold**: Heap > 512MB (536870912 bytes)

**For**: 10 minutos

**Severidade**: Info

**Interpretação**: Heap elevado pode indicar acúmulo de objetos em memória. Monitorar para identificar tendências de crescimento que possam indicar memory leaks.

## Matriz de Severidade

| Severidade | Tempo de Resposta Esperado | Canais de Notificação | Exemplos |
|------------|---------------------------|----------------------|----------|
| **Critical** | Imediato (< 15 minutos) | Email, Slack, PagerDuty | Taxa elevada de exceções |
| **Warning** | Curto prazo (< 1 hora) | Email, Slack | Alta taxa de rejeição, GC Gen2 frequente |
| **Info** | Médio prazo (< 4 horas) | Email | Heap elevado (tendência) |

## Políticas de Notificação

### Agrupamento

Alertas são agrupados por:
- **grafana_folder**: Pasta do Grafana onde o alerta está definido
- **alertname**: Nome do alerta

### Intervalos de Notificação

| Severidade | Group Wait | Group Interval | Repeat Interval |
|------------|-----------|----------------|-----------------|
| Critical | 10s | 2 minutos | 1 hora |
| Warning | 30s | 5 minutos | 4 horas |
| Info | 5 minutos | 30 minutos | 12 horas |

**Definições**:
- **Group Wait**: Tempo de espera antes de enviar a primeira notificação de um grupo
- **Group Interval**: Tempo de espera antes de enviar atualizações sobre novos alertas do mesmo grupo
- **Repeat Interval**: Tempo entre reenvios de notificações para alertas não resolvidos

### Janelas de Manutenção

Período de silêncio configurado:
- **Dias**: Sábado e Domingo
- **Horário**: 02:00 - 04:00
- **Objetivo**: Evitar alertas durante janelas de manutenção programadas

## Configuração de Contact Points

### Padrão (Default Contact Point)

Por padrão, as notificações são enviadas por email para `team@expensemanager.local`.

### Personalização

Para configurar canais de notificação reais, edite a seção `contactPoints` em `alerting.yaml`:

#### Exemplo: Slack

```yaml
contactPoints:
  - orgId: 1
    name: Slack Notifications
    receivers:
      - uid: slack_receiver
        type: slack
        settings:
          url: https://hooks.slack.com/services/YOUR/WEBHOOK/URL
          text: |
            {{ template "expensemanager.message" . }}
          title: |
            {{ template "expensemanager.title" . }}
```

#### Exemplo: Microsoft Teams

```yaml
contactPoints:
  - orgId: 1
    name: Teams Notifications
    receivers:
      - uid: teams_receiver
        type: teams
        settings:
          url: https://outlook.office.com/webhook/YOUR/WEBHOOK/URL
```

#### Exemplo: PagerDuty

```yaml
contactPoints:
  - orgId: 1
    name: PagerDuty Critical
    receivers:
      - uid: pagerduty_receiver
        type: pagerduty
        settings:
          integrationKey: YOUR_INTEGRATION_KEY
          severity: critical
```

## Como Testar os Alertas

### 1. Verificar que os Alertas Foram Carregados

1. Acessar Grafana: `http://localhost:3000`
2. Navegar para **Alerting → Alert rules**
3. Verificar que aparecem 6 regras nas pastas:
   - ExpenseManager Business Metrics (2 alertas)
   - ExpenseManager Runtime .NET (4 alertas)

### 2. Testar Alerta de Alta Taxa de Rejeição

Gerar despesas com valores muito altos para forçar rejeições:

```powershell
# Criar script de teste para rejeições
$baseUrl = "http://localhost:5000"
for ($i = 1; $i -le 30; $i++) {
    $expense = @{
        description = "Teste Rejeição $i"
        amount = 10000 + $i  # Valores altos para forçar rejeição
        category = "Office"
        userId = "test-user"
    }
    Invoke-RestMethod -Uri "$baseUrl/api/expenses" -Method Post -Body ($expense | ConvertTo-Json) -ContentType "application/json"
}
```

**Resultado Esperado**: Após 5 minutos com taxa de rejeição > 20%, o alerta deve disparar.

### 3. Testar Alerta de Latência Alta

Simular latência adicionando delay artificial no serviço de validação (requer modificação temporária no código).

### 4. Testar Alerta de Exceções Frequentes

Submeter requisições malformadas para forçar exceções:

```powershell
$baseUrl = "http://localhost:5000"
for ($i = 1; $i -le 20; $i++) {
    try {
        Invoke-RestMethod -Uri "$baseUrl/api/expenses" -Method Post -Body "invalid json" -ContentType "application/json"
    } catch {
        # Ignorar erros esperados
    }
}
```

**Resultado Esperado**: Após 3 minutos com taxa > 0.1 exceções/segundo, o alerta deve disparar.

### 5. Visualizar Estado dos Alertas

Navegar para **Alerting → Alert rules** e verificar:
- **Normal**: Condição não está sendo atendida (verde)
- **Pending**: Condição está sendo atendida, mas ainda dentro do período "for" (amarelo)
- **Firing**: Alerta disparado após persistir pelo período "for" (vermelho)

### 6. Visualizar Histórico de Alertas

Navegar para **Alerting → Alert groups** para visualizar:
- Alertas ativos agrupados
- Histórico de transições de estado
- Anotações de resolução

## Integração com Dashboard

Os alertas podem ser visualizados diretamente no dashboard através de anotações. Para habilitar:

1. Abrir o dashboard **ExpenseManager - Métricas Customizadas e Runtime .NET**
2. Clicar em **Dashboard settings** (ícone de engrenagem)
3. Navegar para **Annotations**
4. Adicionar nova anotação:
   - **Name**: Alert Annotations
   - **Data source**: Grafana
   - **Filter by alert**: Selecionar alertas relevantes
5. Salvar

Os painéis do dashboard exibirão marcadores verticais indicando quando alertas dispararam.

## Correlação com Traces e Logs

Quando um alerta dispara, utilize os datasources configurados para correlação:

### De Alerta → Traces (via Tempo)

1. Identificar período temporal do alerta
2. Navegar para **Explore → Tempo**
3. Buscar traces no mesmo intervalo temporal
4. Filtrar por labels relevantes (exemplo: `service_name`, `status_code`)

### De Alerta → Logs (via Loki)

1. Identificar período temporal do alerta
2. Navegar para **Explore → Loki**
3. Query de exemplo:
```logql
{service_name="expense-api"} |= "error" | json
```

### Correlação Automática via Datasources

Os datasources estão configurados com correlação automática (ver `datasources.yaml`):
- **Mimir → Tempo**: Via exemplars com trace_id
- **Tempo → Loki**: Via derived fields com trace_id
- **Tempo → Mimir**: Via tracesToMetrics

## Troubleshooting

### Alertas não aparecem no Grafana

1. Verificar logs do Grafana:
```bash
docker-compose logs grafana | grep -i alert
```

2. Verificar sintaxe YAML:
```bash
# Validar sintaxe dos arquivos YAML
yamllint provisioning/alerting/*.yaml
```

3. Confirmar que o diretório de provisioning está montado no Docker:
```yaml
# Em docker-compose.yml
volumes:
  - ./devops/config/grafana/provisioning:/etc/grafana/provisioning
```

### Alertas não disparam mesmo com condição atendida

1. Verificar que o período "for" foi atingido (exemplo: condição deve persistir por 5 minutos)
2. Confirmar que métricas estão disponíveis no Mimir através do Grafana Explore
3. Testar a query PromQL manualmente no Explore para validar sintaxe
4. Verificar estado do alerta em **Alerting → Alert rules** (pode estar em "Pending")

### Notificações não são enviadas

1. Verificar configuração de Contact Points em **Alerting → Contact points**
2. Testar envio manual através do botão "Test" no Contact Point
3. Verificar logs do Grafana para erros de entrega:
```bash
docker-compose logs grafana | grep -i notification
```

### Alerta dispara com falso positivo

1. Ajustar threshold no arquivo `rules.yaml`
2. Aumentar o período "for" para evitar alertas transientes
3. Modificar a query PromQL para filtrar condições específicas

## Boas Práticas

### 1. Ajuste de Thresholds

Os thresholds configurados são valores iniciais baseados em práticas comuns. Ajuste conforme o baseline do seu sistema:

- Monitorar métricas por 1-2 semanas em produção
- Calcular percentis (P95, P99) dos valores normais
- Configurar thresholds acima dos valores normais observados
- Revisar e refinar periodicamente

### 2. Redução de Fadiga de Alertas

Para evitar "alert fatigue":

- Ajustar `repeat_interval` para evitar notificações excessivas
- Utilizar `mute_times` para janelas de manutenção
- Configurar agrupamento adequado para evitar múltiplas notificações do mesmo problema
- Implementar auto-resolução através de runbooks

### 3. Documentação de Runbooks

Para cada alerta, documente:

- **Causa raiz mais comum**: O que geralmente causa este alerta?
- **Passos de investigação**: Como diagnosticar o problema?
- **Ações de mitigação**: Como resolver imediatamente?
- **Correção definitiva**: Como prevenir no futuro?

### 4. Monitoramento de Alertas

Métricas sobre os próprios alertas:

- Taxa de disparo de alertas ao longo do tempo
- Tempo médio de resolução (MTTR)
- Percentual de falsos positivos
- Cobertura de alertas (quais métricas críticas não têm alertas?)

## Conformidade com Laboratório D.3

| Item do Laboratório | Alerta Implementado | Status |
|---------------------|---------------------|--------|
| Alerta de Alta Taxa de Rejeição (> 20%) | `expense_high_rejection_rate` | ✓ Implementado |
| Alerta de Latência Alta (P95 > 200ms) | `expense_high_validation_latency` | ✓ Implementado |
| Alerta de Exceções Frequentes (> 0.1/s) | `dotnet_high_exception_rate` | ✓ Implementado |
| Alerta de GC Gen2 Frequente (> 1/min) | `dotnet_frequent_gen2_gc` | ✓ Implementado |

## Recursos Adicionais

- **Grafana Alerting Documentation**: https://grafana.com/docs/grafana/latest/alerting/
- **PromQL Query Examples**: https://prometheus.io/docs/prometheus/latest/querying/examples/
- **Contact Point Integrations**: https://grafana.com/docs/grafana/latest/alerting/manage-notifications/
- **Alert Rule Examples**: https://grafana.com/docs/grafana/latest/alerting/fundamentals/alert-rules/

## Referências

BEYER, Betsy; JONES, Chris; PETOFF, Jennifer; MURPHY, Niall Richard. **Site Reliability Engineering**: How Google Runs Production Systems. Sebastopol: O'Reilly Media, 2016.

GRAFANA LABS. **Grafana Alerting Documentation**. Grafana Documentation, 2024. Disponível em: https://grafana.com/docs/grafana/latest/alerting/. Acesso em: 30 nov. 2024.

MAJORS, Charity; FONG-JONES, Liz; MIRANDA, George. **Observability Engineering**: Achieving Production Excellence. Sebastopol: O'Reilly Media, 2022.

