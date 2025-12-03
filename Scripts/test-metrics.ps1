# Script para testar metricas customizadas do ExpenseManager
# Cria multiplas despesas e verifica metricas no OpenTelemetry Collector

param(
    [int]$ExpenseCount = 10,
    [string]$SubmissionApiUrl = "http://localhost:5001",
    [string]$CollectorUrl = "http://localhost:8888",
    [string]$MimirUrl = "http://localhost:9009/prometheus"
)

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "TESTE DE METRICAS CUSTOMIZADAS" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

# Teste de conectividade
Write-Host "[1/4] Verificando conectividade..." -ForegroundColor Yellow
try {
    $null = Invoke-WebRequest -Uri "$SubmissionApiUrl/health" -Method Get -ErrorAction Stop -TimeoutSec 5
    Write-Host "  [OK] Submission API esta acessivel" -ForegroundColor Green
} catch {
    Write-Host "  [ERRO] Erro ao acessar Submission API: $_" -ForegroundColor Red
    exit 1
}

try {
    $null = Invoke-WebRequest -Uri "$CollectorUrl/metrics" -Method Get -ErrorAction Stop -TimeoutSec 5
    Write-Host "  [OK] OpenTelemetry Collector esta acessivel`n" -ForegroundColor Green
} catch {
    Write-Host "  [ERRO] Erro ao acessar OpenTelemetry Collector: $_" -ForegroundColor Red
    exit 1
}

# Criar despesas de teste (50% validas, 50% invalidas)
Write-Host "[2/4] Criando $ExpenseCount despesas de teste (50% validas, 50% invalidas)..." -ForegroundColor Yellow
$validCategories = @("Food", "Transport", "Office")
$invalidCategories = @("Entertainment", "Healthcare", "Gaming")
$users = @("user1", "user2", "user3")
$createdExpenses = @()
$validCount = 0
$invalidCount = 0

for ($i = 1; $i -le $ExpenseCount; $i++) {
    # Alternar entre valida e invalida
    $isValid = ($i % 2 -eq 1)
    $userId = $users[$i % $users.Length]
    $timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    
    if ($isValid) {
        # Despesa VALIDA: categoria valida e valor entre 1 e 10000
        $amount = [math]::Round((Get-Random -Minimum 10 -Maximum 5000), 2)
        $category = $validCategories[$i % $validCategories.Length]
        $validationType = "VALIDA"
        $validCount++
    } else {
        # Despesa INVALIDA: alternar entre categoria invalida e valor invalido
        if ($i % 4 -eq 0) {
            # Categoria invalida
            $amount = [math]::Round((Get-Random -Minimum 10 -Maximum 1000), 2)
            $category = $invalidCategories[$i % $invalidCategories.Length]
            $validationType = "INVALIDA (categoria)"
        } else {
            # Valor invalido (acima de 10000 ou abaixo de 1)
            if ($i % 8 -eq 2) {
                $amount = [math]::Round((Get-Random -Minimum 10001 -Maximum 15000), 2)
                $validationType = "INVALIDA (valor alto)"
            } else {
                $amount = [math]::Round((Get-Random -Minimum 0.1 -Maximum 0.9), 2)
                $validationType = "INVALIDA (valor baixo)"
            }
            $category = $validCategories[$i % $validCategories.Length]
        }
        $invalidCount++
    }
    
    $expense = @{
        userId = $userId
        amount = $amount
        category = $category
        description = "Teste de metricas - despesa $i ($validationType)"
    } | ConvertTo-Json

    try {
        $response = Invoke-RestMethod -Uri "$SubmissionApiUrl/api/expenses" -Method Post `
            -Body $expense -ContentType "application/json" -ErrorAction Stop
        
        # Armazenar informacoes completas da despesa
        $expenseInfo = [PSCustomObject]@{
            ExpenseId = if ($response.id) { $response.id } elseif ($response.expenseId) { $response.expenseId } else { "N/A" }
            UserId = $userId
            Amount = $amount
            Category = $category
            Description = "Teste de metricas - despesa $i ($validationType)"
            Timestamp = $timestamp
            ValidationStatus = $validationType
        }
        $createdExpenses += $expenseInfo
        
        $statusColor = if ($isValid) { "Green" } else { "Yellow" }
        Write-Host "  [OK] Despesa $i criada - Valor: $amount | Categoria: $category | Status: $validationType" -ForegroundColor $statusColor
    } catch {
        Write-Host "  [ERRO] Falha ao criar despesa $i : $_" -ForegroundColor Red
    }
}

Write-Host "`n  Total de despesas criadas: $($createdExpenses.Count) (Validas: $validCount | Invalidas: $invalidCount)" -ForegroundColor Green

# Exibir tabela de despesas criadas
Write-Host "`nDespesas Cadastradas:" -ForegroundColor Cyan
Write-Host ""
Write-Host "| ExpenseId | UserId | Amount   | Category      | Status                   | Timestamp          |" -ForegroundColor White
Write-Host "| --------- | ------ | -------- | ------------- | ------------------------ | ------------------ |" -ForegroundColor White

foreach ($expense in $createdExpenses) {
    $expenseIdStr = $expense.ExpenseId.ToString().PadRight(9)
    $userIdStr = $expense.UserId.PadRight(6)
    $amountStr = $expense.Amount.ToString("F2").PadRight(8)
    $categoryStr = $expense.Category.PadRight(13)
    $statusStr = $expense.ValidationStatus.PadRight(24)
    $timestampStr = $expense.Timestamp.PadRight(18)
    
    $lineColor = if ($expense.ValidationStatus -eq "VALIDA") { "Green" } else { "Yellow" }
    Write-Host "| $expenseIdStr | $userIdStr | $amountStr | $categoryStr | $statusStr | $timestampStr |" -ForegroundColor $lineColor
}
Write-Host ""

# Aguardar processamento
Write-Host "`n[3/4] Aguardando processamento (30 segundos)..." -ForegroundColor Yellow
Start-Sleep -Seconds 30

# Consultar metricas no Mimir
Write-Host "`n[4/4] Consultando metricas customizadas no Mimir..." -ForegroundColor Yellow

try {
    # Obter lista de todas as metricas do Mimir
    $labelsResponse = Invoke-WebRequest -Uri "$MimirUrl/api/v1/label/__name__/values" -Method Get
    $allMetrics = ($labelsResponse.Content | ConvertFrom-Json).data
    
    # Filtrar apenas metricas expensemanager
    $expensemanagerMetrics = $allMetrics | Where-Object { $_ -like "expensemanager*" }

    # Metricas customizadas para buscar (nomes base)
    $customMetrics = @(
        "expensemanager_expenses_submitted_total",
        "expensemanager_expenses_validated_total",
        "expensemanager_expenses_approved_total",
        "expensemanager_expenses_rejected_total",
        "expensemanager_expense_amount_currency",
        "expensemanager_validation_duration_seconds",
        "expensemanager_risk_analysis_duration_seconds",
        "expensemanager_approval_decision_duration_seconds",
        "expensemanager_notifications_sent_total",
        "expensemanager_payments_processed_total",
        "expensemanager_analytics_events_processed_total",
        "expensemanager_risk_score_current"
    )

    Write-Host "`nMetricas Customizadas Encontradas:" -ForegroundColor Cyan
    $foundCount = 0
    foreach ($metric in $customMetrics) {
        # Para histogramas, verificar se existe _bucket, _sum ou _count
        $found = $false
        if ($metric -like "*_duration_seconds" -or $metric -like "*_amount_currency") {
            $bucketMetric = "${metric}_bucket"
            if ($expensemanagerMetrics -contains $bucketMetric) {
                $found = $true
                $foundCount++
                Write-Host "  [OK] $metric (histograma com bucket/sum/count)" -ForegroundColor Green
                
                # Consultar valor atual
                try {
                    $queryResponse = Invoke-WebRequest -Uri "$MimirUrl/api/v1/query?query=$bucketMetric" -Method Get
                    $queryData = ($queryResponse.Content | ConvertFrom-Json).data.result
                    if ($queryData.Count -gt 0) {
                        Write-Host "      Encontrado $($queryData.Count) series temporais" -ForegroundColor Gray
                    }
                } catch {
                    # Ignorar erros de query
                }
            }
        } else {
            if ($expensemanagerMetrics -contains $metric) {
                $found = $true
                $foundCount++
                Write-Host "  [OK] $metric" -ForegroundColor Green
                
                # Consultar valor atual
                try {
                    $queryResponse = Invoke-WebRequest -Uri "$MimirUrl/api/v1/query?query=$metric" -Method Get
                    $queryData = ($queryResponse.Content | ConvertFrom-Json).data.result
                    if ($queryData.Count -gt 0) {
                        $firstValue = $queryData[0].value[1]
                        Write-Host "      Valor atual: $firstValue" -ForegroundColor Gray
                    }
                } catch {
                    # Ignorar erros de query
                }
            }
        }
        
        if (-not $found) {
            Write-Host "  [AVISO] $metric (nao encontrada)" -ForegroundColor Yellow
        }
    }

    Write-Host "`nResumo:" -ForegroundColor Cyan
    if ($foundCount -gt 0) {
        Write-Host "  Total de metricas customizadas encontradas: $foundCount/$($customMetrics.Count)" -ForegroundColor Green
    } else {
        Write-Host "  Total de metricas customizadas encontradas: $foundCount/$($customMetrics.Count)" -ForegroundColor Yellow
    }

    # Metricas de runtime .NET
    Write-Host "`nMetricas de Runtime .NET:" -ForegroundColor Cyan
    $runtimeMetrics = $expensemanagerMetrics | Where-Object { $_ -notlike "expensemanager_*" }
    $dotnetRuntimeCount = ($allMetrics | Where-Object { $_ -like "process_runtime_dotnet*" }).Count
    
    if ($dotnetRuntimeCount -gt 0) {
        Write-Host "  [OK] .NET Runtime: $dotnetRuntimeCount metricas encontradas" -ForegroundColor Green
    } else {
        Write-Host "  [AVISO] .NET Runtime: Nenhuma metrica encontrada" -ForegroundColor Yellow
    }
    
    # Mostrar todas as metricas expensemanager encontradas
    Write-Host "`nTodas as metricas 'expensemanager' no Mimir ($($expensemanagerMetrics.Count)):" -ForegroundColor Cyan
    foreach ($metric in $expensemanagerMetrics | Sort-Object) {
        Write-Host "  - $metric" -ForegroundColor Gray
    }
    
    # Verificar metricas de validacao especificamente
    Write-Host "`nMetricas de Validacao (despesas validas vs invalidas):" -ForegroundColor Cyan
    try {
        # Validacao com sucesso
        $validQuery = "expensemanager_expenses_validated_total{valid=`"true`"}"
        $validResponse = Invoke-WebRequest -Uri "$MimirUrl/api/v1/query?query=$validQuery" -Method Get
        $validData = ($validResponse.Content | ConvertFrom-Json).data.result
        if ($validData.Count -gt 0) {
            $validTotal = ($validData | ForEach-Object { [double]$_.value[1] } | Measure-Object -Sum).Sum
            Write-Host "  [OK] Despesas validas: $validTotal" -ForegroundColor Green
        } else {
            Write-Host "  [AVISO] Nenhuma despesa valida encontrada" -ForegroundColor Yellow
        }
        
        # Validacao com erro
        $invalidQuery = "expensemanager_expenses_validated_total{valid=`"false`"}"
        $invalidResponse = Invoke-WebRequest -Uri "$MimirUrl/api/v1/query?query=$invalidQuery" -Method Get
        $invalidData = ($invalidResponse.Content | ConvertFrom-Json).data.result
        if ($invalidData.Count -gt 0) {
            $invalidTotal = ($invalidData | ForEach-Object { [double]$_.value[1] } | Measure-Object -Sum).Sum
            Write-Host "  [OK] Despesas invalidas: $invalidTotal" -ForegroundColor Yellow
        } else {
            Write-Host "  [AVISO] Nenhuma despesa invalida encontrada (aguarde processamento ou gere despesas invalidas)" -ForegroundColor Yellow
        }
        
        if ($validData.Count -gt 0 -and $invalidData.Count -gt 0) {
            $totalValidations = $validTotal + $invalidTotal
            $validPercent = [math]::Round(($validTotal / $totalValidations) * 100, 2)
            $invalidPercent = [math]::Round(($invalidTotal / $totalValidations) * 100, 2)
            Write-Host "`n  Distribuicao: $validPercent% validas | $invalidPercent% invalidas" -ForegroundColor Cyan
        }
    } catch {
        Write-Host "  [AVISO] Erro ao consultar metricas de validacao (podem ainda nao ter sido processadas)" -ForegroundColor Yellow
    }

} catch {
    Write-Host "  [ERRO] Erro ao consultar metricas: $_" -ForegroundColor Red
    Write-Host "  Detalhes: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "TESTE CONCLUIDO" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

Write-Host "Para visualizar metricas no Grafana:" -ForegroundColor Yellow
Write-Host "  1. Acesse http://localhost:3000" -ForegroundColor White
Write-Host "  2. Va em Explore" -ForegroundColor White
Write-Host "  3. Selecione 'Mimir' como data source" -ForegroundColor White
Write-Host "  4. Execute queries PromQL como:" -ForegroundColor White
Write-Host "`n     Metricas de Submissao:" -ForegroundColor Cyan
Write-Host "     - rate(expensemanager_expenses_submitted_total[5m])" -ForegroundColor Gray
Write-Host "     - sum by (category) (rate(expensemanager_expenses_submitted_total[5m]))" -ForegroundColor Gray
Write-Host "`n     Metricas de Validacao:" -ForegroundColor Cyan
Write-Host "     - sum(rate(expensemanager_expenses_validated_total{valid=`"true`"}[5m]))" -ForegroundColor Gray
Write-Host "     - sum(rate(expensemanager_expenses_validated_total{valid=`"false`"}[5m]))" -ForegroundColor Gray
Write-Host "     - sum by (category, valid) (rate(expensemanager_expenses_validated_total[5m]))" -ForegroundColor Gray
Write-Host "`n     Percentual de Validacao:" -ForegroundColor Cyan
Write-Host "     - (sum(rate(expensemanager_expenses_validated_total{valid=`"true`"}[5m])) / sum(rate(expensemanager_expenses_validated_total[5m]))) * 100" -ForegroundColor Gray
Write-Host "`n     Latencias (P95):" -ForegroundColor Cyan
Write-Host "     - histogram_quantile(0.95, sum by (le) (rate(expensemanager_validation_duration_seconds_bucket[5m])))" -ForegroundColor Gray
Write-Host "     - histogram_quantile(0.95, sum by (le, category) (rate(expensemanager_expense_amount_currency_bucket[5m])))" -ForegroundColor Gray
Write-Host ""
