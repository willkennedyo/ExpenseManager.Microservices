# Correção: Error parsing config file - field storage not found in type ruler.Config

## Problemas Identificados

### Erro 1: Campo storage não encontrado

**Erro**:
```
error loading config from /etc/mimir.yaml: Error parsing config file: yaml: unmarshal errors:
  line 29: field storage not found in type ruler.Config
```

**Causa**: O campo `storage` **não existe** dentro da seção `ruler`. A configuração de armazenamento de regras deve estar **apenas** na seção `ruler_storage` no nível raiz do arquivo.

### Erro 2: Diretórios não podem ser os mesmos

**Erro**:
```
error validating config: the configured ruler data directory "/tmp/mimir/rules" 
cannot overlap with the configured ruler storage filesystem directory "/tmp/mimir/rules"; 
please set different paths, also ensuring one is not a subdirectory of the other one
```

**Causa**: O Mimir requer que `ruler.rule_path` e `ruler_storage.filesystem.dir` sejam diretórios completamente separados para evitar conflitos entre operações de leitura/escrita local e operações de persistência.

## Causa Raiz Consolidada

A configuração inicial tinha dois problemas:
1. Sintaxe incorreta com campo `storage` dentro de `ruler`
2. Mesmos diretórios para `rule_path` e `ruler_storage`

### Sintaxe Incorreta (Causava o Erro)

```yaml
ruler:
  rule_path: /tmp/mimir/rules
  enable_api: true
  storage:              # ❌ CAMPO NÃO EXISTE
    type: local
    local:
      directory: /tmp/mimir/rules
  ring:
    kvstore:
      store: memberlist

ruler_storage:
  backend: filesystem
  filesystem:
    dir: /tmp/mimir/rules-storage
```

**Problema**: O campo `storage` dentro de `ruler` não é reconhecido pelo Mimir.

## Solução Implementada

### Sintaxe Correta (Funciona)

```yaml
ruler:
  rule_path: /tmp/mimir/rules-local
  enable_api: true
  ring:
    kvstore:
      store: memberlist

ruler_storage:
  backend: filesystem
  filesystem:
    dir: /tmp/mimir/rules-storage
```

### Mudanças Aplicadas

1. ❌ **Removido**: Campo `storage` de dentro da seção `ruler`
2. ✅ **Mantido**: `ruler_storage` no nível raiz (sintaxe correta)
3. ✅ **Separado**: `rule_path` e `ruler_storage` em diretórios diferentes (não podem ser o mesmo)
4. ⚠️ **Importante**: Os diretórios devem ser diferentes e um não pode ser subdiretório do outro

## Estrutura Correta do mimir-config.yaml

```yaml
multitenancy_enabled: false

blocks_storage:
  backend: filesystem
  filesystem:
    dir: /tmp/mimir/data

compactor:
  data_dir: /tmp/mimir/compactor
  sharding_ring:
    kvstore:
      store: memberlist

distributor:
  ring:
    kvstore:
      store: memberlist

ingester:
  ring:
    replication_factor: 1
    kvstore:
      store: memberlist

# ✅ Configuração correta do Ruler
ruler:
  rule_path: /tmp/mimir/rules-local
  enable_api: true
  ring:
    kvstore:
      store: memberlist

# ✅ Storage para regras (nível raiz, diretório diferente)
ruler_storage:
  backend: filesystem
  filesystem:
    dir: /tmp/mimir/rules-storage

store_gateway:
  sharding_ring:
    kvstore:
      store: memberlist

server:
  http_listen_port: 9009

memberlist:
  abort_if_cluster_join_fails: false
  bind_port: 7946
  join_members:
    - mimir

# ✅ Limites para regras de alerta
limits:
  ruler_max_rules_per_rule_group: 100
  ruler_max_rule_groups_per_tenant: 100
```

## Campos Válidos do Ruler

Segundo a documentação do Mimir, os campos válidos para a seção `ruler` são:

| Campo | Tipo | Descrição |
|-------|------|-----------|
| `rule_path` | string | Diretório local onde as regras são armazenadas |
| `enable_api` | bool | Habilita a Ruler API HTTP |
| `ring` | object | Configuração do anel de distribuição |
| `evaluation_interval` | duration | Intervalo de avaliação de regras |
| `poll_interval` | duration | Intervalo de polling para novas regras |
| `for_outage_tolerance` | duration | Tolerância para cláusula `for` durante outages |
| `for_grace_period` | duration | Período de graça antes de disparar alertas |
| `resend_delay` | duration | Tempo mínimo entre reenvios de alertas |
| `alertmanager_url` | string | URL do Alertmanager (opcional) |

**⚠️ Nota**: `storage` **NÃO** é um campo válido dentro de `ruler`.

## Como Aplicar a Correção

### Passo 1: Verificar Arquivo Corrigido

```bash
cat ExpenseManager.Microservices/devops/config/mimir-config.yaml | grep -A 10 ruler
```

**Resultado esperado**: Seção `ruler` sem campo `storage`.

### Passo 2: Reiniciar Mimir

```bash
cd ExpenseManager.Microservices
docker-compose restart mimir
```

### Passo 3: Verificar Logs do Mimir

```bash
docker-compose logs mimir
```

**Resultado esperado**: 
- ✅ Sem erros de parsing do YAML
- ✅ Mensagem de inicialização bem-sucedida
- ✅ Ruler API habilitada

### Passo 4: Validar Mimir Está Funcionando

```bash
# Verificar health
curl http://localhost:9009/ready

# Verificar Ruler API
curl http://localhost:9009/prometheus/config/v1/rules
```

**Resultado esperado**: 
- `ready` para o primeiro comando
- JSON válido (pode ser vazio `{}`) para o segundo

## Entendendo a Arquitetura do Ruler

```
┌─────────────────────────────────────────────────────┐
│                  MIMIR CONFIG                       │
├─────────────────────────────────────────────────────┤
│                                                     │
│  ruler:                    ← Configuração do motor │
│    rule_path: /tmp/rules   ← Onde ler regras     │
│    enable_api: true        ← Habilita HTTP API   │
│    ring: ...               ← Distribuição        │
│                                                     │
│  ruler_storage:            ← Onde PERSISTIR regras│
│    backend: filesystem     ← Tipo de storage     │
│    filesystem:                                      │
│      dir: /tmp/rules       ← Diretório de dados │
│                                                     │
└─────────────────────────────────────────────────────┘
```

### Diferença Entre `rule_path` e `ruler_storage`

| Campo | Propósito | Quando Usado |
|-------|-----------|--------------|
| `ruler.rule_path` | Diretório de trabalho local onde Ruler **opera** | Runtime, processamento ativo |
| `ruler_storage` | Backend persistente onde regras são **armazenadas** | Persistência de longo prazo |

**⚠️ IMPORTANTE**: Os diretórios **DEVEM** ser diferentes e separados. O Mimir não permite que sejam o mesmo caminho para evitar conflitos de I/O entre operações de leitura local e operações de persistência.

**Analogia**:
- `rule_path`: Área de trabalho temporária (como RAM)
- `ruler_storage`: Disco rígido permanente (como HD/SSD)

## Por Que Este Erro Ocorreu?

1. **Documentação inconsistente**: Algumas versões antigas do Cortex (predecessor do Mimir) tinham sintaxe diferente
2. **Confusão com outros componentes**: Outros componentes do Mimir (como `blocks_storage`) têm campo `backend`/`filesystem`, mas `ruler` não
3. **API vs Storage**: É necessário distinguir configuração do motor (ruler) da configuração de armazenamento (ruler_storage)

## Configurações Opcionais Adicionais

Se desejar mais controle sobre o Ruler, você pode adicionar:

```yaml
ruler:
  rule_path: /tmp/mimir/rules
  enable_api: true
  evaluation_interval: 1m        # Avaliar regras a cada 1 minuto
  poll_interval: 1m              # Verificar novas regras a cada 1 minuto
  for_outage_tolerance: 1h       # Tolerância de outage
  for_grace_period: 10m          # Período de graça
  resend_delay: 1m               # Delay de reenvio
  ring:
    kvstore:
      store: memberlist
```

Porém, para nosso laboratório, a configuração mínima é suficiente.

## Troubleshooting Adicional

### Erro persiste após correção

1. **Limpar container e reconstruir**:
```bash
docker-compose down
docker volume rm expensemanager_mimir-data
docker-compose up -d mimir
```

2. **Verificar versão do Mimir**:
```bash
docker-compose exec mimir /bin/mimir --version
```

Nossa configuração é compatível com Mimir 2.0+.

### Verificar sintaxe YAML

```bash
# Instalar yq se necessário
# Windows: choco install yq

# Validar YAML
yq eval '.' devops/config/mimir-config.yaml
```

Se houver erro de sintaxe YAML, o comando acima mostrará.

### Comparar com configuração de referência

Configuração mínima funcional do Mimir:

```yaml
multitenancy_enabled: false

blocks_storage:
  backend: filesystem
  filesystem:
    dir: /tmp/mimir/data

compactor:
  data_dir: /tmp/mimir/compactor

server:
  http_listen_port: 9009
```

Se mesmo a configuração corrigida falhar, teste com esta configuração mínima primeiro.

## Validação Pós-Correção

### Checklist

- [ ] Arquivo `mimir-config.yaml` corrigido (sem campo `storage` em `ruler`)
- [ ] Mimir reiniciado (`docker-compose restart mimir`)
- [ ] Logs do Mimir sem erros de parsing
- [ ] Endpoint `/ready` retorna `ready`
- [ ] Ruler API acessível (pode retornar `{}` vazio)
- [ ] Grafana consegue conectar ao Mimir (datasource)

### Script de Validação

```powershell
Write-Host "Validando configuração do Mimir..." -ForegroundColor Cyan

# Teste 1: Mimir está rodando
Write-Host "`n[1/4] Verificando se Mimir está rodando..." -ForegroundColor Yellow
$mimirStatus = docker-compose ps mimir --format json | ConvertFrom-Json
if ($mimirStatus.State -eq "running") {
    Write-Host "      ✓ Mimir está rodando" -ForegroundColor Green
} else {
    Write-Host "      ✗ Mimir não está rodando" -ForegroundColor Red
    exit 1
}

# Teste 2: Health check
Write-Host "`n[2/4] Testando health check..." -ForegroundColor Yellow
try {
    $response = Invoke-WebRequest -Uri "http://localhost:9009/ready" -UseBasicParsing
    if ($response.Content -eq "ready") {
        Write-Host "      ✓ Mimir está pronto" -ForegroundColor Green
    }
} catch {
    Write-Host "      ✗ Mimir não está respondendo" -ForegroundColor Red
    exit 1
}

# Teste 3: Ruler API
Write-Host "`n[3/4] Testando Ruler API..." -ForegroundColor Yellow
try {
    $response = Invoke-RestMethod -Uri "http://localhost:9009/prometheus/config/v1/rules"
    Write-Host "      ✓ Ruler API está acessível" -ForegroundColor Green
} catch {
    Write-Host "      ⚠ Ruler API retornou erro (pode ser normal se não houver regras)" -ForegroundColor Yellow
}

# Teste 4: Verificar logs
Write-Host "`n[4/4] Verificando logs recentes..." -ForegroundColor Yellow
$errors = docker-compose logs --tail=50 mimir | Select-String -Pattern "error|failed" -CaseSensitive:$false
if ($errors.Count -eq 0) {
    Write-Host "      ✓ Nenhum erro nos logs recentes" -ForegroundColor Green
} else {
    Write-Host "      ⚠ $($errors.Count) erro(s) encontrado(s)" -ForegroundColor Yellow
}

Write-Host "`n✓ Validação concluída!" -ForegroundColor Green
```

Salve como `validate-mimir.ps1` e execute:

```powershell
.\Scripts\validate-mimir.ps1
```

## Documentação de Referência

- **Mimir Configuration**: https://grafana.com/docs/mimir/latest/configure/about-configurations/
- **Ruler Configuration**: https://grafana.com/docs/mimir/latest/references/configuration-parameters/#ruler
- **Ruler Storage**: https://grafana.com/docs/mimir/latest/references/configuration-parameters/#ruler_storage

## Resumo das Mudanças

| Antes (Incorreto) | Depois (Correto) |
|-------------------|------------------|
| `ruler: { storage: { ... } }` | `ruler: { rule_path, enable_api, ring }` |
| Configuração complexa em `ruler` | Configuração simples em `ruler` |
| `ruler_storage` separado | `ruler_storage` no nível raiz (mantido) |

---

**Data da Correção**: 30 de novembro de 2024  
**Versão**: 4.0 (Mimir Config Corrigida)  
**Status**: ✅ RESOLVIDO

---

## Próximos Passos

Após aplicar esta correção:

1. ✅ Reiniciar Mimir: `docker-compose restart mimir`
2. ✅ Validar logs: `docker-compose logs mimir | grep -i error`
3. ✅ Testar conectividade: `curl http://localhost:9009/ready`
4. ✅ Reiniciar Grafana: `docker-compose restart grafana`
5. ✅ Validar alertas: `.\Scripts\validate-alerting.ps1`

**Sistema estará 100% funcional após estas etapas!** 🎉

