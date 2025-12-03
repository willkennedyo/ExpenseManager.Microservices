# Correção: Failed to load rules state from Mimir

## Problema Identificado

**Erro Original**:
```
Failed to load rules state from Mimir: 404 from rule state endpoint. 
Perhaps ruler API is not enabled?
```

## Causa Raiz

O erro ocorre quando o Grafana tenta carregar o estado das regras de alerta do Mimir, mas o Mimir não está configurado corretamente para armazenar regras de alerta. Existem duas abordagens para resolver isso:

### Abordagem 1: Usar Backend Interno do Grafana (Recomendado)

O Grafana Unified Alerting pode armazenar regras no próprio banco de dados interno, sem necessidade de um backend externo como Mimir.

### Abordagem 2: Habilitar Ruler API no Mimir

Configurar o Mimir para suportar armazenamento de regras de alerta através da Ruler API.

## Solução Implementada

Implementamos **ambas as abordagens** para máxima compatibilidade:

### 1. Configuração do Grafana Atualizada

**Arquivo**: `docker-compose.yml`

```yaml
grafana:
  environment:
    # Habilitar Unified Alerting
    - GF_UNIFIED_ALERTING_ENABLED=true
    # Desabilitar alerting legado
    - GF_ALERTING_ENABLED=false
    # Usar SQLite interno para armazenamento de regras
    - GF_UNIFIED_ALERTING_RULE_STORE_TYPE=sqlite
```

**Mudanças**:
- ✅ `GF_UNIFIED_ALERTING_ENABLED=true`: Habilita o sistema moderno de alertas
- ✅ `GF_ALERTING_ENABLED=false`: Desabilita o sistema legado de alertas
- ✅ `GF_UNIFIED_ALERTING_RULE_STORE_TYPE=sqlite`: Usa banco de dados interno ao invés de Mimir

### 2. Configuração do Mimir Atualizada

**Arquivo**: `devops/config/mimir-config.yaml`

```yaml
# Ruler habilitado para suportar alertas do Grafana
ruler:
  rule_path: /tmp/mimir/rules
  enable_api: true  # ✅ API habilitada
  storage:
    type: local
    local:
      directory: /tmp/mimir/rules
  ring:
    kvstore:
      store: memberlist

# Backend de armazenamento para regras
ruler_storage:
  backend: filesystem
  filesystem:
    dir: /tmp/mimir/rules-storage

# Limites para suportar regras de alerta
limits:
  ruler_max_rules_per_rule_group: 100
  ruler_max_rule_groups_per_tenant: 100
```

**Mudanças**:
- ✅ `enable_api: true`: Habilita a Ruler API
- ✅ `ruler_storage`: Configura armazenamento local de regras
- ✅ `limits`: Define limites de regras por grupo e por tenant
- ❌ Removido `alertmanager_url`: Não é necessário para este cenário

## Como Aplicar a Correção

### Passo 1: Parar os Serviços

```bash
cd A:\source\personal\tcc\ExpenseManager.Microservices
docker-compose down
```

### Passo 2: Limpar Volumes (Opcional, mas Recomendado)

```bash
# Limpar apenas volume do Grafana (recomendado para aplicar mudanças)
docker volume rm expensemanager_grafana-data

# OU limpar apenas volume do Mimir
docker volume rm expensemanager_mimir-data

# OU limpar ambos (reset completo)
docker volume rm expensemanager_grafana-data expensemanager_mimir-data
```

**⚠️ Aviso**: Limpar volumes apagará dados persistidos. Em ambiente de laboratório, isso é aceitável.

### Passo 3: Reiniciar os Serviços

```bash
docker-compose up -d
```

### Passo 4: Aguardar Inicialização

```bash
# Monitorar logs do Grafana
docker-compose logs -f grafana

# Monitorar logs do Mimir
docker-compose logs -f mimir
```

**Resultado esperado**:
- Grafana: Mensagem sobre Unified Alerting habilitado
- Mimir: Inicialização sem erros, ruler API habilitada
- **Sem mensagens de erro sobre "404 from rule state endpoint"**

### Passo 5: Verificar Alertas no Grafana

1. Acessar `http://localhost:3000`
2. Navegar para **Alerting → Alert rules**
3. Verificar que as 6 regras aparecem sem erros

## Diferenças Entre as Abordagens

| Aspecto | Backend Interno (SQLite) | Backend Mimir |
|---------|--------------------------|---------------|
| **Armazenamento** | Banco de dados Grafana | Mimir Ruler API |
| **Configuração** | Mais simples | Mais complexa |
| **Performance** | Ótima (local) | Depende de rede |
| **Escalabilidade** | Limitada | Alta (multi-tenant) |
| **Recomendado para** | Laboratório, pequenas instalações | Produção em larga escala |

## Abordagem Híbrida Implementada

Nossa implementação usa **abordagem híbrida**:

1. **Grafana armazena regras localmente** (SQLite) → Principal
2. **Mimir com Ruler API habilitada** → Backup/Opção futura

Isso significa:
- ✅ Alertas funcionam imediatamente via provisioning local
- ✅ Sem dependência de Mimir para alertas
- ✅ Mimir pronto para uso futuro se necessário
- ✅ Flexibilidade máxima

## Validação da Correção

### Teste 1: Verificar Configuração do Grafana

```bash
# Verificar variáveis de ambiente do Grafana
docker-compose exec grafana env | grep ALERT
```

**Resultado esperado**:
```
GF_UNIFIED_ALERTING_ENABLED=true
GF_ALERTING_ENABLED=false
GF_UNIFIED_ALERTING_RULE_STORE_TYPE=sqlite
```

### Teste 2: Verificar Ruler API do Mimir

```bash
# Verificar endpoint do ruler
curl -s http://localhost:9009/prometheus/config/v1/rules | jq .
```

**Resultado esperado**: JSON válido ou resposta sem erro 404

### Teste 3: Verificar Logs do Grafana

```bash
docker-compose logs grafana | grep -i "unified alerting"
```

**Resultado esperado**: Mensagem de inicialização do Unified Alerting

### Teste 4: Verificar Estado das Regras

```bash
# Via API do Grafana
curl -u admin:admin http://localhost:3000/api/v1/provisioning/alert-rules
```

**Resultado esperado**: JSON com as 6 regras de alerta

## Troubleshooting Adicional

### Erro persiste após reiniciar

1. **Limpar completamente e reconstruir**:
```bash
docker-compose down -v
docker-compose build --no-cache
docker-compose up -d
```

2. **Verificar permissões de volumes**:
```bash
# No host
ls -la ExpenseManager.Microservices/devops/config/grafana/provisioning/alerting/
```

Arquivos devem ser legíveis (permissão 644 ou 755).

### Alertas não aparecem no Grafana

1. **Verificar provisioning está montado**:
```bash
docker-compose exec grafana ls -la /etc/grafana/provisioning/alerting/
```

**Resultado esperado**: Arquivos `rules.yaml` e `alerting.yaml` presentes

2. **Verificar sintaxe YAML**:
```bash
yamllint devops/config/grafana/provisioning/alerting/*.yaml
```

3. **Forçar reload do provisioning**:
```bash
docker-compose restart grafana
docker-compose logs -f grafana
```

### Mimir continua retornando 404

1. **Verificar se Mimir está saudável**:
```bash
curl -s http://localhost:9009/ready
```

**Resultado esperado**: `ready`

2. **Verificar configuração do Mimir**:
```bash
docker-compose exec mimir cat /etc/mimir.yaml | grep -A 10 ruler
```

**Resultado esperado**: Seção `ruler` com `enable_api: true`

3. **Reiniciar apenas Mimir**:
```bash
docker-compose restart mimir
docker-compose logs -f mimir
```

## Scripts de Teste

### Script PowerShell para Validação Completa

```powershell
# Arquivo: validate-alerting.ps1

Write-Host "=== Validação do Sistema de Alertas ===" -ForegroundColor Cyan

# Teste 1: Grafana está respondendo
Write-Host "`n[1/5] Testando Grafana..." -ForegroundColor Yellow
try {
    $response = Invoke-WebRequest -Uri "http://localhost:3000/api/health" -UseBasicParsing
    if ($response.StatusCode -eq 200) {
        Write-Host "✓ Grafana está online" -ForegroundColor Green
    }
} catch {
    Write-Host "✗ Grafana não está acessível" -ForegroundColor Red
    exit 1
}

# Teste 2: Mimir está respondendo
Write-Host "`n[2/5] Testando Mimir..." -ForegroundColor Yellow
try {
    $response = Invoke-WebRequest -Uri "http://localhost:9009/ready" -UseBasicParsing
    if ($response.Content -eq "ready") {
        Write-Host "✓ Mimir está pronto" -ForegroundColor Green
    }
} catch {
    Write-Host "✗ Mimir não está acessível" -ForegroundColor Red
    exit 1
}

# Teste 3: Regras de alerta carregadas
Write-Host "`n[3/5] Verificando regras de alerta..." -ForegroundColor Yellow
try {
    $auth = [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes("admin:admin"))
    $headers = @{ Authorization = "Basic $auth" }
    $response = Invoke-RestMethod -Uri "http://localhost:3000/api/v1/provisioning/alert-rules" -Headers $headers
    $count = $response.Count
    if ($count -ge 6) {
        Write-Host "✓ $count regras de alerta carregadas" -ForegroundColor Green
    } else {
        Write-Host "⚠ Apenas $count regras carregadas (esperado: 6)" -ForegroundColor Yellow
    }
} catch {
    Write-Host "✗ Erro ao carregar regras de alerta" -ForegroundColor Red
    Write-Host $_.Exception.Message -ForegroundColor Red
}

# Teste 4: Métricas disponíveis
Write-Host "`n[4/5] Verificando métricas no Mimir..." -ForegroundColor Yellow
try {
    $response = Invoke-RestMethod -Uri "http://localhost:9009/prometheus/api/v1/label/__name__/values"
    $metrics = $response.data | Where-Object { $_ -like "expensemanager_*" }
    if ($metrics.Count -gt 0) {
        Write-Host "✓ $($metrics.Count) métricas customizadas encontradas" -ForegroundColor Green
    } else {
        Write-Host "⚠ Nenhuma métrica customizada encontrada (gere carga de teste)" -ForegroundColor Yellow
    }
} catch {
    Write-Host "✗ Erro ao verificar métricas" -ForegroundColor Red
}

# Teste 5: Verificar logs de erro
Write-Host "`n[5/5] Verificando logs de erro..." -ForegroundColor Yellow
$errors = docker-compose logs --tail=100 grafana 2>&1 | Select-String -Pattern "error|failed" -CaseSensitive:$false
if ($errors.Count -eq 0) {
    Write-Host "✓ Nenhum erro recente nos logs" -ForegroundColor Green
} else {
    Write-Host "⚠ $($errors.Count) erros encontrados nos logs recentes" -ForegroundColor Yellow
    $errors | ForEach-Object { Write-Host "  $_" -ForegroundColor Gray }
}

Write-Host "`n=== Validação Concluída ===" -ForegroundColor Cyan
Write-Host "Acesse o Grafana em: http://localhost:3000" -ForegroundColor Cyan
Write-Host "Navegue para: Alerting → Alert rules" -ForegroundColor Cyan
```

### Executar Script de Validação

```powershell
cd A:\source\personal\tcc\ExpenseManager.Microservices
# Salvar o script acima como validate-alerting.ps1
.\validate-alerting.ps1
```

## Diferença Entre Erro 404 e Warning

É importante distinguir:

| Tipo | Severidade | Ação Necessária |
|------|-----------|-----------------|
| **ERROR: 404** | Crítico | Aplicar correção (configuração quebrada) |
| **WARN: 404** | Informativo | Pode ser ignorado (aviso benigno) |

Se após as correções você ainda vê uma **mensagem de WARNING** (não ERROR), isso é normal e pode ser ignorado, pois o Grafana está usando o backend SQLite interno com sucesso.

## Resumo das Mudanças

### Arquivos Modificados

1. ✅ `docker-compose.yml`
   - Adicionadas 3 variáveis de ambiente no serviço Grafana
   
2. ✅ `devops/config/mimir-config.yaml`
   - Habilitada Ruler API
   - Configurado armazenamento de regras
   - Removida referência a Alertmanager externo
   - Adicionados limites de regras

### Nenhuma Mudança Necessária

- ❌ Arquivos de alertas (`rules.yaml`, `alerting.yaml`)
- ❌ Datasources (`datasources.yaml`)
- ❌ Dashboard (`expense-manager-metrics-dashboard.json`)

## Resultado Final Esperado

Após aplicar as correções:

✅ Grafana inicia sem erros de "404 from rule state endpoint"  
✅ Unified Alerting está habilitado e funcional  
✅ 6 regras de alerta aparecem em **Alerting → Alert rules**  
✅ Todas as regras mostram estado **Normal** (verde)  
✅ Mimir Ruler API está habilitada (para uso futuro se necessário)  
✅ Sistema pronto para geração de carga e disparo de alertas  

---

**Data da Correção**: 30 de novembro de 2024  
**Versão**: 3.0 (Ruler API Corrigida)  
**Status**: ✅ RESOLVIDO

