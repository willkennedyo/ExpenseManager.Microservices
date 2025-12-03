# Referência Rápida - Alertas do ExpenseManager

## Tabela de Alertas

| # | Nome do Alerta | Métrica | Threshold | Severidade | For | Ação Recomendada |
|---|----------------|---------|-----------|------------|-----|------------------|
| 1 | **Alta Taxa de Rejeição** | Taxa de rejeição de despesas | > 20% | Warning | 5m | Investigar regras de validação e padrões de submissão |
| 2 | **Latência Alta na Validação** | P95 de latência de validação | > 200ms | Warning | 5m | Verificar gargalos no serviço de validação |
| 3 | **Taxa Elevada de Exceções** | Taxa de exceções .NET | > 0.1/s (6/min) | Critical | 3m | Analisar logs e traces urgentemente |
| 4 | **GC Gen2 Frequente** | Taxa de coletas Gen2 | > 1/min | Warning | 5m | Investigar memory leaks e alocações excessivas |
| 5 | **Saturação Thread Pool** | Tamanho da fila do thread pool | > 50 items | Warning | 2m | Otimizar tarefas assíncronas ou escalar recursos |
| 6 | **Heap Elevado** | Tamanho do heap .NET | > 512MB | Info | 10m | Monitorar tendência de crescimento de memória |

## Queries PromQL por Alerta

### 1. Alta Taxa de Rejeição (> 20%)

```promql
(
  sum(rate(expensemanager_expenses_rejected_total[5m]))
  /
  (sum(rate(expensemanager_expenses_approved_total[5m])) + sum(rate(expensemanager_expenses_rejected_total[5m])))
) * 100 > 20
```

### 2. Latência Alta (P95 > 200ms)

```promql
histogram_quantile(0.95, sum by (le) (rate(expensemanager_validation_duration_seconds_bucket[5m]))) > 0.200
```

### 3. Exceções Frequentes (> 0.1/s)

```promql
sum(rate(process_runtime_dotnet_exceptions_count_total[5m])) > 0.1
```

### 4. GC Gen2 Frequente (> 1/min)

```promql
sum by (service_name) (rate(process_runtime_dotnet_gc_collections_count_total{generation="gen2"}[5m])) > 0.016
```

### 5. Saturação Thread Pool (> 50 items)

```promql
sum by (service_name) (process_runtime_dotnet_thread_pool_queue_length) > 50
```

### 6. Heap Elevado (> 512MB)

```promql
sum by (service_name) (process_runtime_dotnet_gc_heap_size_bytes) > 536870912
```

## Fluxo de Investigação por Alerta

### 🔴 Alta Taxa de Rejeição

1. **Dashboard**: Verificar painel "Aprovações vs Rejeições"
2. **Drill-down**: Analisar rejeições por razão (reason label)
3. **Query detalhada**:
   ```promql
   sum by (reason) (rate(expensemanager_expenses_rejected_total[5m]))
   ```
4. **Correlação**: Verificar se há pico de submissões de alto valor
5. **Ação**: Ajustar regras de negócio ou comunicar políticas aos usuários

### ⚠️ Latência Alta na Validação

1. **Dashboard**: Verificar painel "Latências P95 por Etapa"
2. **Comparação**: Verificar se outras etapas também estão lentas
3. **Traces**: Buscar traces no Tempo do serviço de validação
   ```
   service.name="expense-api" span.name="ValidateExpense"
   ```
4. **Logs**: Verificar logs do serviço
   ```logql
   {service_name="expense-api"} |= "validation" | json
   ```
5. **Ação**: Otimizar lógica de validação ou escalar serviço

### 🔴 Taxa Elevada de Exceções (CRÍTICO)

1. **Dashboard**: Verificar painel "Taxa de Exceções por Serviço"
2. **Identificar serviço**: Qual microsserviço está gerando exceções?
3. **Logs urgentes**:
   ```logql
   {service_name="NOME_SERVICO"} |= "exception" | json | level="error"
   ```
4. **Traces correlacionados**: Buscar traces com erro
   ```
   service.name="NOME_SERVICO" status=error
   ```
5. **Ação imediata**: Rollback se deploy recente, escalar incidente

### ⚠️ GC Gen2 Frequente

1. **Dashboard**: Verificar painel "GC Collections por Geração"
2. **Heap**: Verificar painel "Tamanho do Heap .NET"
3. **Tendência**: Heap está crescendo continuamente?
4. **Query diagnóstica**:
   ```promql
   # Alocações por segundo
   sum by (service_name) (rate(process_runtime_dotnet_gc_allocations_size_bytes_total[5m]))
   ```
5. **Ação**: Análise de memory profiling, identificar leaks

### ⚠️ Saturação Thread Pool

1. **Dashboard**: Verificar painéis de Thread Pool
2. **Correlação**: Verificar se há pico de requisições
3. **Query complementar**:
   ```promql
   # Taxa de itens completados
   sum by (service_name) (rate(process_runtime_dotnet_thread_pool_completed_items_count_total[5m]))
   ```
4. **Ação**: Otimizar código assíncrono, revisar uso de Task.Run()

### ℹ️ Heap Elevado

1. **Dashboard**: Verificar tendência de crescimento no painel de Heap
2. **GC**: Verificar se GC Gen2 também está elevado
3. **Monitorar**: Se heap continua crescendo após GC, indica leak
4. **Ação**: Monitoramento contínuo, preparar análise de memória

## Integração com Notificações

### Formato de Mensagem de Alerta

```
🔴 [CRITICAL] Taxa Elevada de Exceções .NET

Alerta: dotnet_high_exception_rate
Severidade: critical
Categoria: runtime
Time: platform

Resumo: Taxa de exceções acima de 0.1 por segundo

Descrição: A taxa de exceções .NET está em 0.234 exceções/segundo 
(14.0 exceções/minuto), acima do threshold de 0.1/s (6/min). 
Verifique logs e traces para identificar a causa raiz.

Status: Firing
```

### Canais de Notificação Recomendados

| Severidade | Canal Primário | Canal Secundário | On-Call |
|------------|----------------|------------------|---------|
| Critical | Slack + Email | PagerDuty | Sim |
| Warning | Slack + Email | - | Não |
| Info | Email | - | Não |

## Checklist de Resposta a Incidentes

Quando um alerta dispara:

- [ ] **Reconhecer** o alerta (silenciar temporariamente se necessário)
- [ ] **Avaliar impacto**: Quantos usuários afetados? Serviço degradado ou indisponível?
- [ ] **Verificar dashboard**: Confirmar visualmente a anomalia
- [ ] **Correlacionar**: Buscar traces e logs do período
- [ ] **Identificar mudanças**: Deploy recente? Mudança de configuração?
- [ ] **Mitigar**: Aplicar correção temporária se possível
- [ ] **Escalar**: Se necessário, chamar especialista ou gerente
- [ ] **Documentar**: Registrar ações tomadas e timeline
- [ ] **Resolver**: Aplicar correção definitiva
- [ ] **Post-mortem**: Após resolução, documentar causa raiz e prevenção

## Comandos Úteis

### Verificar alertas via API do Grafana

```bash
# Listar todas as regras de alerta
curl -X GET http://admin:admin@localhost:3000/api/v1/provisioning/alert-rules

# Verificar estado de um alerta específico
curl -X GET http://admin:admin@localhost:3000/api/alertmanager/grafana/api/v2/alerts
```

### Forçar avaliação de alertas

```bash
# Reiniciar Grafana para recarregar provisioning
docker-compose restart grafana
```

### Testar Contact Point

Via interface Grafana:
1. **Alerting → Contact points**
2. Selecionar contact point
3. Clicar em **Test**
4. Verificar recebimento da notificação

## Métricas SLI/SLO Recomendadas

Com base nos alertas, definir SLIs (Service Level Indicators):

| SLI | Objetivo (SLO) | Alerta Associado |
|-----|----------------|------------------|
| Taxa de aprovação | > 80% | Alta taxa de rejeição |
| Latência P95 validação | < 200ms | Latência alta na validação |
| Taxa de erro (exceções) | < 0.1% | Taxa elevada de exceções |
| Disponibilidade | > 99.5% | Múltiplos alertas |

## Contatos de Escalação

| Time | Responsabilidade | Alertas | Contato |
|------|------------------|---------|---------|
| **Expense Management** | Lógica de negócio | Alta rejeição, Latência | team-expense@company.local |
| **Platform** | Runtime e infraestrutura | Exceções, GC, Thread Pool | team-platform@company.local |
| **On-Call** | Incidentes críticos | Severidade Critical | oncall@company.local |

---

**Última atualização**: 30 de novembro de 2024  
**Versão**: 1.0  
**Laboratório**: D.3 - Análise de Métricas Customizadas e Runtime .NET

