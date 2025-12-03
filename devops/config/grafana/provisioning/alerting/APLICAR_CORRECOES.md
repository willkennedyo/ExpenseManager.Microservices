# 🚀 Guia Rápido - Aplicar Todas as Correções

## Status das Correções

✅ **Arquivo corrigido**: `devops/config/mimir-config.yaml`
- ✅ Removido campo `storage` incorreto dentro de `ruler`
- ✅ Separados os diretórios: `rules-local` vs `rules-storage`

## Como Aplicar AGORA

### Opção 1: Reinício Completo (Recomendado) ⭐

```bash
cd A:\source\personal\tcc\ExpenseManager.Microservices

# Parar tudo
docker-compose down

# Iniciar novamente
docker-compose up -d
```

⏱️ **Tempo**: ~2 minutos  
✅ **Garante**: Configuração limpa

### Opção 2: Reiniciar Apenas Mimir

```bash
cd A:\source\personal\tcc\ExpenseManager.Microservices

# Reiniciar apenas Mimir
docker-compose restart mimir

# Aguardar 10 segundos
timeout 10

# Reiniciar Grafana
docker-compose restart grafana
```

⏱️ **Tempo**: ~30 segundos

---

## Validação Rápida

### 1. Verificar Logs do Mimir

```bash
docker-compose logs mimir --tail=50
```

**✅ O que procurar**:
- Mensagem de inicialização bem-sucedida
- **SEM** erros de "field storage not found"
- **SEM** erros de "directory overlap"

### 2. Testar Mimir

```bash
curl http://localhost:9009/ready
```

**✅ Resposta esperada**: `ready`

### 3. Testar Ruler API

```bash
curl http://localhost:9009/prometheus/config/v1/rules
```

**✅ Resposta esperada**: JSON (pode ser `{}` vazio)

### 4. Verificar Grafana

1. Acessar: `http://localhost:3000`
2. Ir para: **Alerting → Alert rules**
3. Verificar: **6 regras** em estado **Normal** (verde)

---

## Script de Validação Automática

```powershell
# Validar tudo de uma vez
cd A:\source\personal\tcc\ExpenseManager.Microservices
.\Scripts\validate-alerting.ps1
```

Este script verifica automaticamente:
- ✅ Grafana está online
- ✅ Mimir está respondendo
- ✅ Ruler API funciona
- ✅ 6 regras de alerta carregadas
- ✅ Métricas disponíveis
- ✅ Sem erros nos logs

---

## Problemas Resolvidos

### ❌ Erro 1: "field storage not found"
**Status**: ✅ RESOLVIDO  
**Correção**: Removido campo `storage` de dentro de `ruler`

### ❌ Erro 2: "directory overlap"
**Status**: ✅ RESOLVIDO  
**Correção**: Separados diretórios para `rules-local` e `rules-storage`

### ❌ Erro 3: "404 from rule state endpoint"
**Status**: ✅ RESOLVIDO  
**Correção**: Grafana usando SQLite interno

### ❌ Erro 4: "failed to parse expression"
**Status**: ✅ RESOLVIDO  
**Correção**: Queries PromQL diretas sem expressões complexas

---

## Configuração Final do Mimir

```yaml
ruler:
  rule_path: /tmp/mimir/rules-local      # ← Diretório de trabalho
  enable_api: true                        # ← API habilitada
  ring:
    kvstore:
      store: memberlist

ruler_storage:
  backend: filesystem
  filesystem:
    dir: /tmp/mimir/rules-storage        # ← Diretório de persistência

limits:
  ruler_max_rules_per_rule_group: 100
  ruler_max_rule_groups_per_tenant: 100
```

---

## Configuração Final do Grafana

```yaml
# Em docker-compose.yml
grafana:
  environment:
    - GF_UNIFIED_ALERTING_ENABLED=true
    - GF_ALERTING_ENABLED=false
    - GF_UNIFIED_ALERTING_RULE_STORE_TYPE=sqlite
```

---

## O Que Esperar Após Correções

### ✅ Logs do Mimir (Bons)

```
level=info msg="Starting Mimir"
level=info msg="Ruler API enabled"
level=info msg="Server listening on :9009"
```

### ❌ Logs do Mimir (Ruins)

```
level=error msg="field storage not found"          ← Não deve aparecer
level=error msg="directory overlap"                ← Não deve aparecer
level=error msg="error loading config"             ← Não deve aparecer
```

### ✅ Grafana - Alert Rules

```
📁 ExpenseManager Alerts
  📁 ExpenseManager Business Metrics
    🟢 Alta Taxa de Rejeição de Despesas (Normal)
    🟢 Latência Alta na Validação (Normal)
  📁 ExpenseManager Runtime .NET
    🟢 Taxa Elevada de Exceções .NET (Normal)
    🟢 Coletas Frequentes de GC Gen2 (Normal)
    🟢 Saturação do Thread Pool .NET (Normal)
    🟢 Tamanho Elevado do Heap .NET (Normal)
```

---

## Próximos Passos

### 1. Após Validação Bem-Sucedida

```powershell
# Gerar carga de teste
.\Scripts\test-metrics.ps1 -ExpenseCount 50

# Aguardar 60 segundos
Start-Sleep -Seconds 60

# Verificar métricas no dashboard
# http://localhost:3000 → Dashboard: ExpenseManager - Métricas
```

### 2. Testar Disparo de Alertas

```powershell
# Forçar alta taxa de rejeição (valores muito altos)
.\Scripts\test-metrics.ps1 -ExpenseCount 30 -MinAmount 10000 -MaxAmount 15000

# Após 5 minutos, verificar alertas em Firing
# http://localhost:3000 → Alerting → Alert rules
```

---

## Documentação de Referência

| Documento | Para Que Serve |
|-----------|----------------|
| `FIX_MIMIR_CONFIG.md` | Detalhes técnicos das correções do Mimir |
| `TROUBLESHOOTING_FIX.md` | Correção de queries PromQL |
| `FIX_RULER_API.md` | Correção do erro 404 |
| `README.md` | Documentação completa do sistema |
| `QUICK_REFERENCE.md` | Referência rápida para incidentes |
| `SOLUCAO_COMPLETA.md` | Resumo executivo de tudo |

---

## Troubleshooting

### Se ainda houver erro após aplicar correções

```bash
# Reset completo
cd A:\source\personal\tcc\ExpenseManager.Microservices
docker-compose down -v
docker-compose up -d

# Aguardar inicialização (2 minutos)
timeout 120

# Validar
.\Scripts\validate-alerting.ps1
```

### Se docker-compose não funcionar

```bash
# Verificar se Docker está rodando
docker version

# Verificar containers
docker ps -a

# Ver logs específicos
docker logs expense-mimir
docker logs expense-grafana
```

### Se precisar de ajuda

1. **Verificar logs**: `docker-compose logs mimir grafana`
2. **Consultar documentação**: Arquivos `.md` em `provisioning/alerting/`
3. **Validar YAML**: https://www.yamllint.com/

---

## Resumo Visual

```
ANTES (❌ Não Funcionava)
═════════════════════════════════════
ruler:
  storage:           ← ERRO: Campo não existe
    type: local
  rule_path: /rules
  
ruler_storage:
  dir: /rules        ← ERRO: Mesmo diretório


DEPOIS (✅ Funciona)
═════════════════════════════════════
ruler:
  rule_path: /rules-local      ← Trabalho
  enable_api: true
  
ruler_storage:
  backend: filesystem
  filesystem:
    dir: /rules-storage        ← Persistência
```

---

## Checklist Final

Marque cada item após validação:

- [ ] `docker-compose up -d` executado sem erros
- [ ] Mimir responde em `http://localhost:9009/ready`
- [ ] Ruler API responde em `http://localhost:9009/prometheus/config/v1/rules`
- [ ] Grafana acessível em `http://localhost:3000`
- [ ] 6 regras de alerta aparecem em **Alerting → Alert rules**
- [ ] Todas as regras em estado **Normal** (verde)
- [ ] Dashboard acessível: **ExpenseManager - Métricas**
- [ ] Sem erros nos logs: `docker-compose logs mimir grafana | grep -i error`

---

## Status Final

Quando todos os itens acima estiverem marcados:

🎉 **SISTEMA 100% FUNCIONAL!**

Você pode prosseguir com o **Laboratório D.3**:
- ✅ Dashboard funcional
- ✅ 6 alertas operacionais
- ✅ Métricas customizadas disponíveis
- ✅ Métricas de runtime .NET disponíveis
- ✅ Correlação entre pilares de observabilidade

---

**Última Atualização**: 30 de novembro de 2024  
**Versão**: 5.0 (Final - Todas as Correções Aplicadas)  
**Status**: ✅ PRONTO PARA USO

