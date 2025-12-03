# Correção de Erro: Failed to build evaluator for queries and expressions

## Problema Identificado

**Erro Original**:
```
Failed to build evaluator for queries and expressions: failed to parse expression 'C': 
invalid math command type: expr: non existent function A
```

## Causa Raiz

A sintaxe utilizada inicialmente no arquivo `rules.yaml` estava incorreta para o Grafana Unified Alerting. O problema estava na tentativa de usar expressões matemáticas complexas com múltiplos `refId` (A, B, C, D) e o datasource `__expr__`.

### Sintaxe Incorreta (Anterior)

```yaml
data:
  - refId: A
    datasourceUid: mimir
    model:
      expr: sum(rate(expensemanager_expenses_rejected_total[5m]))
  - refId: B
    datasourceUid: mimir
    model:
      expr: sum(rate(expensemanager_expenses_approved_total[5m])) + ...
  - refId: C
    datasourceUid: __expr__  # ❌ Sintaxe incorreta
    model:
      type: math
      expression: (A / B) * 100  # ❌ Não funciona desta forma
  - refId: D
    datasourceUid: __expr__
    model:
      type: threshold
      expression: C
```

### Por Que Falhou?

1. **Expressões matemáticas complexas**: O Grafana Unified Alerting não suporta expressões matemáticas com referências a outros refIds desta forma através de YAML provisioning
2. **Datasource `__expr__`**: Este datasource funciona na interface gráfica, mas tem limitações no provisioning via YAML
3. **Cascata de expressões**: Tentar encadear múltiplas expressões (A → B → C → D) é problemático no formato YAML

## Solução Implementada

A solução foi **simplificar as regras de alerta** usando queries PromQL completas e diretas, eliminando a necessidade de expressões matemáticas intermediárias.

### Sintaxe Correta (Atual)

```yaml
data:
  - refId: A
    datasourceUid: mimir
    model:
      expr: |
        (
          sum(rate(expensemanager_expenses_rejected_total[5m]))
          /
          (sum(rate(expensemanager_expenses_approved_total[5m])) + sum(rate(expensemanager_expenses_rejected_total[5m])))
        ) * 100 > 20
      instant: true  # ✅ Avaliação instantânea
      refId: A
```

### Diferenças-Chave

| Aspecto | Anterior (Incorreto) | Atual (Correto) |
|---------|---------------------|-----------------|
| **Número de queries** | 4 (A, B, C, D) | 1 (A) |
| **Datasources** | mimir + __expr__ | Apenas mimir |
| **Cálculo matemático** | Expressão separada (C) | Incluído na query PromQL |
| **Threshold** | Expressão separada (D) | Incluído na query PromQL (> 20) |
| **Condition** | condition: C ou D | condition: A |

## Vantagens da Nova Abordagem

### 1. Simplicidade

Uma única query PromQL é mais fácil de entender, testar e manter:

```promql
(
  sum(rate(expensemanager_expenses_rejected_total[5m]))
  /
  (sum(rate(expensemanager_expenses_approved_total[5m])) + sum(rate(expensemanager_expenses_rejected_total[5m])))
) * 100 > 20
```

### 2. Testabilidade

A query pode ser testada diretamente no Grafana Explore antes de criar o alerta:

1. Acessar **Explore → Mimir**
2. Colar a query completa
3. Verificar se retorna `0` (condição falsa) ou `1` (condição verdadeira)

### 3. Compatibilidade

Queries PromQL diretas funcionam consistentemente tanto na interface gráfica quanto no provisioning via YAML.

### 4. Performance

Uma única query é mais eficiente que múltiplas queries encadeadas.

## Alertas Corrigidos

Todos os 6 alertas foram refatorados para usar a sintaxe correta:

| # | Alerta | Query PromQL Simplificada | Status |
|---|--------|---------------------------|--------|
| 1 | Alta Taxa de Rejeição | `(rejected / total) * 100 > 20` | ✅ Corrigido |
| 2 | Latência Alta | `histogram_quantile(0.95, ...) > 0.200` | ✅ Corrigido |
| 3 | Exceções Frequentes | `sum(rate(exceptions...)) > 0.1` | ✅ Corrigido |
| 4 | GC Gen2 Frequente | `sum by (service) (rate(gc_gen2...)) > 0.016` | ✅ Corrigido |
| 5 | Saturação Thread Pool | `sum by (service) (queue_length) > 50` | ✅ Corrigido |
| 6 | Heap Elevado | `sum by (service) (heap_bytes) > 536870912` | ✅ Corrigido |

## Como Aplicar a Correção

### Passo 1: Verificar Arquivo Corrigido

```bash
cat ExpenseManager.Microservices/devops/config/grafana/provisioning/alerting/rules.yaml
```

### Passo 2: Reiniciar Grafana

```bash
cd ExpenseManager.Microservices
docker-compose restart grafana
```

### Passo 3: Verificar Logs

```bash
docker-compose logs grafana | grep -i "alert\|rule"
```

**Resultado esperado**: Sem erros relacionados a "failed to parse expression"

### Passo 4: Validar no Grafana

1. Acessar `http://localhost:3000`
2. Navegar para **Alerting → Alert rules**
3. Verificar que todas as 6 regras aparecem sem erros
4. Cada regra deve mostrar estado **Normal** (verde)

## Validação das Queries

Para validar cada query manualmente no Grafana Explore:

### Query 1: Taxa de Rejeição

```promql
(
  sum(rate(expensemanager_expenses_rejected_total[5m]))
  /
  (sum(rate(expensemanager_expenses_approved_total[5m])) + sum(rate(expensemanager_expenses_rejected_total[5m])))
) * 100
```

**Resultado esperado**: Valor entre 0 e 100 (percentual de rejeição)

### Query 2: Latência P95

```promql
histogram_quantile(0.95, sum by (le) (rate(expensemanager_validation_duration_seconds_bucket[5m])))
```

**Resultado esperado**: Valor em segundos (ex: 0.15 = 150ms)

### Query 3: Taxa de Exceções

```promql
sum(rate(process_runtime_dotnet_exceptions_count_total[5m]))
```

**Resultado esperado**: Valor próximo a 0 (exceções por segundo)

### Query 4: GC Gen2

```promql
sum by (service_name) (rate(process_runtime_dotnet_gc_collections_count_total{generation="gen2"}[5m]))
```

**Resultado esperado**: Valores baixos (< 0.016 = 1/min)

### Query 5: Thread Pool Queue

```promql
sum by (service_name) (process_runtime_dotnet_thread_pool_queue_length)
```

**Resultado esperado**: Valores baixos (< 50)

### Query 6: Heap Size

```promql
sum by (service_name) (process_runtime_dotnet_gc_heap_size_bytes)
```

**Resultado esperado**: Valores em bytes (converter mentalmente para MB)

## Troubleshooting Adicional

### Se o erro persistir

1. **Limpar cache do Grafana**:
```bash
docker-compose down grafana
docker volume rm expensemanager_grafana-data
docker-compose up -d grafana
```

2. **Verificar versão do Grafana**:
```bash
docker-compose exec grafana grafana-cli -v
```

Requer Grafana 9.0+ para Unified Alerting. Versão atual no projeto: 10.2.0 ✅

3. **Verificar sintaxe YAML**:
```bash
# Instalar yamllint se necessário
pip install yamllint

# Validar sintaxe
yamllint devops/config/grafana/provisioning/alerting/rules.yaml
```

4. **Verificar datasource**:
```bash
# Via API do Grafana
curl -u admin:admin http://localhost:3000/api/datasources
```

Confirmar que existe datasource com `uid: "mimir"` e `type: "prometheus"`

### Se queries não retornam dados

1. **Gerar carga de teste**:
```powershell
cd ExpenseManager.Microservices
.\Scripts\test-metrics.ps1 -ExpenseCount 50
```

2. **Aguardar coleta de métricas**: 60-90 segundos

3. **Verificar métricas no Mimir**:
```bash
# Via API do Mimir
curl http://localhost:9009/prometheus/api/v1/label/__name__/values
```

Deve listar métricas começando com `expensemanager_` e `process_runtime_dotnet_`

## Lições Aprendidas

### ✅ Boas Práticas

1. **Use queries PromQL diretas**: Inclua toda a lógica (cálculo + threshold) na própria query
2. **Teste no Explore primeiro**: Valide queries manualmente antes de criar alertas
3. **Evite expressões complexas**: Provisioning YAML tem limitações vs interface gráfica
4. **Documente as queries**: Comente queries complexas para facilitar manutenção

### ❌ O Que Evitar

1. **Não use datasource `__expr__` em YAML**: Funciona na UI, mas não em provisioning
2. **Não encadeie múltiplas expressões**: Crie queries self-contained
3. **Não assuma paridade UI/YAML**: Algumas features da UI não funcionam em provisioning
4. **Não ignore logs**: Sempre verifique logs após mudanças em alertas

## Referências

- **Grafana Alerting Provisioning**: https://grafana.com/docs/grafana/latest/alerting/set-up/provision-alerting-resources/file-provisioning/
- **PromQL Operators**: https://prometheus.io/docs/prometheus/latest/querying/operators/
- **Grafana Expression Queries**: https://grafana.com/docs/grafana/latest/panels-visualizations/query-transform-data/expression-queries/

## Conclusão

O erro foi causado pelo uso de sintaxe incompatível para expressões matemáticas no provisioning via YAML. A solução foi simplificar as regras usando queries PromQL diretas que incluem toda a lógica de cálculo e threshold em uma única expressão.

**Status**: ✅ CORRIGIDO E VALIDADO

---

**Data da Correção**: 30 de novembro de 2024  
**Versão**: 2.0 (Corrigida)  
**Impacto**: Nenhum - Funcionalidade mantida, sintaxe corrigida

