# Script para gerar tabelas de correlacao entre logs, traces e metricas
# Baseado no Laboratorio D.4 - Correlacao entre Pilares de Observabilidade

[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [ValidatePattern('^[a-f0-9]{32}$')]
    [string]$TraceId,

    [Parameter(Mandatory=$false)]
    [string]$LokiUrl = "http://localhost:3100",

    [Parameter(Mandatory=$false)]
    [string]$TempoUrl = "http://localhost:3200"
)

[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8

# Event ID mapping
$EventMap = @{
    "1001" = "ExpenseSubmitted"
    "1002" = "ExpenseValidated"
    "1003" = "ExpenseValidationErrors"
    "2001" = "RiskAnalysisStarted"
    "2002" = "RiskAnalysisCompleted"
    "2003" = "HighRiskDetected"
    "3001" = "ApprovalDecision"
    "3002" = "AwaitingDecision"
    "4001" = "NotificationSent"
    "4002" = "NotificationFailed"
    "5001" = "PaymentStarted"
    "5002" = "PaymentProcessed"
    "5003" = "PaymentFailed"
    "6001" = "AnalyticsEventProcessed"
    "6002" = "AnalyticsAggregation"
    "7001" = "PostApprovalStarted"
    "7002" = "PostApprovalCompleted"
    "10001" = "WorkerStarted"
    "10002" = "WorkerProcessingStarted"
    "10003" = "WorkerReceivedData"
}

function Get-LokiLogs {
    param([string]$Id)
    
    Write-Host "`n[1/3] Consultando Loki..." -ForegroundColor Cyan
    
    $query = "{service_name=~`"ExpenseManager.*`"} | json | traceid=`"$Id`""
    $end = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
    $start = $end - 86400
    
    $encodedQuery = [System.Web.HttpUtility]::UrlEncode($query)
    $url = "$LokiUrl/loki/api/v1/query_range?query=$encodedQuery&start=${start}000000000&end=${end}000000000&limit=1000"
    
    try {
        $response = Invoke-RestMethod -Uri $url -Method Get -ErrorAction Stop
        
        if ($response.status -eq "success" -and $response.data.result.Count -gt 0) {
            $logs = @()
            
            foreach ($stream in $response.data.result) {
                $serviceName = $stream.stream.service_name
                # EventId pode vir como label do stream
                $streamEventId = if ($stream.stream.PSObject.Properties['EventId']) { $stream.stream.EventId } else { $null }
                
                foreach ($entry in $stream.values) {
                    $timestamp = [long]$entry[0]
                    $logLine = $entry[1]
                    
                    try {
                        $logJson = $logLine | ConvertFrom-Json
                        
                        # Converter nanosegundos para DateTime
                        $timestampMs = [long]($timestamp / 1000000)
                        $dt = [DateTimeOffset]::FromUnixTimeMilliseconds($timestampMs).LocalDateTime
                        
                        # Tentar pegar EventId de diferentes localizacoes
                        $eventIdValue = $null
                        
                        # Prioridade: stream label > attributes > root
                        if ($streamEventId) {
                            $eventIdValue = $streamEventId
                        }
                        elseif ($logJson.attributes -and $logJson.attributes.PSObject.Properties['EventId']) {
                            $eventIdValue = $logJson.attributes.EventId
                        }
                        elseif ($logJson.PSObject.Properties['EventId']) {
                            $eventIdValue = $logJson.EventId
                        }
                        
                        $logs += [PSCustomObject]@{
                            Timestamp = $dt
                            TimestampUnix = $timestamp
                            ServiceName = $serviceName
                            EventId = $eventIdValue
                            Body = $logJson.body
                            Severity = $logJson.severity
                            SpanId = $logJson.spanid
                            TraceId = $logJson.traceid
                        }
                    }
                    catch {}
                }
            }
            
            $logs = $logs | Sort-Object TimestampUnix
            Write-Host "  [OK] Encontrados $($logs.Count) logs" -ForegroundColor Green
            return $logs
        }
        else {
            Write-Host "  [WARN] Nenhum log encontrado" -ForegroundColor Yellow
            return @()
        }
    }
    catch {
        Write-Host "  [ERROR] Erro ao consultar Loki: $_" -ForegroundColor Red
        return @()
    }
}

function Convert-Base64ToHex {
    param([string]$base64)
    
    if ([string]::IsNullOrEmpty($base64)) { return "" }
    
    try {
        $bytes = [Convert]::FromBase64String($base64)
        $hex = [BitConverter]::ToString($bytes).Replace("-", "").ToLower()
        return $hex
    }
    catch {
        return $base64
    }
}

function Test-TempoConnection {
    param([string]$Url)
    
    try {
        $null = Invoke-RestMethod -Uri "$Url/api/echo" -Method Get -TimeoutSec 3 -ErrorAction Stop
        return $true
    }
    catch {
        return $false
    }
}

function Get-TempoTrace {
    param([string]$Id)
    
    Write-Host "`n[2/3] Consultando Tempo..." -ForegroundColor Cyan
    
    # Verificar conectividade
    if (-not (Test-TempoConnection -Url $TempoUrl)) {
        Write-Host "  [ERROR] Tempo nao esta acessivel em $TempoUrl" -ForegroundColor Red
        Write-Host "  Verifique se o servico esta rodando: docker-compose ps tempo" -ForegroundColor Gray
        return @()
    }
    
    $url = "$TempoUrl/api/traces/$Id"
    
    try {
        $response = Invoke-RestMethod -Uri $url -Method Get -ErrorAction Stop
        
        if ($response.batches -and $response.batches.Count -gt 0) {
            $spans = @()
            
            foreach ($batch in $response.batches) {
                $serviceName = ($batch.resource.attributes | Where-Object { $_.key -eq "service.name" }).value.stringValue
                
                foreach ($scopeSpan in $batch.scopeSpans) {
                    foreach ($span in $scopeSpan.spans) {
                        $spanIdHex = Convert-Base64ToHex $span.spanId
                        $parentSpanIdHex = if ($span.parentSpanId) { Convert-Base64ToHex $span.parentSpanId } else { "" }
                        
                        $startTime = [long]$span.startTimeUnixNano
                        $endTime = [long]$span.endTimeUnixNano
                        $durationMs = [math]::Round(($endTime - $startTime) / 1000000, 2)
                        
                        # Converter nanosegundos para DateTime
                        $startTimeMs = [long]($startTime / 1000000)
                        $dt = [DateTimeOffset]::FromUnixTimeMilliseconds($startTimeMs).LocalDateTime
                        
                        $status = if ($span.status.code -eq 2) { "ERROR" } else { "OK" }
                        
                        $spans += [PSCustomObject]@{
                            SpanName = $span.name
                            SpanId = $spanIdHex
                            ServiceName = $serviceName
                            StartTime = $dt
                            StartTimeUnix = $startTime
                            DurationMs = $durationMs
                            Status = $status
                        }
                    }
                }
            }
            
            $spans = $spans | Sort-Object StartTimeUnix
            Write-Host "  [OK] Encontrados $($spans.Count) spans" -ForegroundColor Green
            return $spans
        }
        else {
            Write-Host "  [WARN] Nenhum trace encontrado" -ForegroundColor Yellow
            return @()
        }
    }
    catch {
        $errorMsg = $_.Exception.Message
        
        if ($errorMsg -match "404" -or $errorMsg -match "Not Found" -or $errorMsg -match "Não Localizado") {
            Write-Host "  [WARN] Trace nao encontrado no Tempo (404)" -ForegroundColor Yellow
            Write-Host "  Possíveis causas:" -ForegroundColor Gray
            Write-Host "    - Trace expirou (retenção do Tempo)" -ForegroundColor Gray
            Write-Host "    - TraceId incorreto ou nao existe" -ForegroundColor Gray
            Write-Host "    - Aguarde 10-30s se o trace for muito recente" -ForegroundColor Gray
        }
        else {
            Write-Host "  [ERROR] Erro ao consultar Tempo: $errorMsg" -ForegroundColor Red
        }
        return @()
    }
}

Add-Type -AssemblyName System.Web

Write-Host "`n============================================================" -ForegroundColor Cyan
Write-Host "  CORRELACAO ENTRE PILARES DE OBSERVABILIDADE" -ForegroundColor Cyan
Write-Host "  Laboratorio D.4 - ExpenseManager.Microservices" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

# Buscar dados
$logs = Get-LokiLogs -Id $TraceId
$spans = Get-TempoTrace -Id $TraceId

# TABELA 1: Timeline baseada em Logs
Write-Host "`n============================================================" -ForegroundColor Cyan
Write-Host "  TIMELINE BASEADA EM LOGS" -ForegroundColor Cyan
Write-Host "============================================================`n" -ForegroundColor Cyan

if ($logs.Count -gt 0) {
    $logTable = @()
    
    foreach ($log in $logs) {
        $time = $log.Timestamp.ToString("HH:mm:ss.fff")
        $eventId = if ($log.EventId) { $log.EventId } else { "" }
        $eventDesc = if ($eventId -and $EventMap.ContainsKey($eventId)) { $EventMap[$eventId] } else { $eventId }
        $svc = $log.ServiceName -replace "ExpenseManager\.", ""
        
        $logTable += [PSCustomObject]@{
            Timestamp = $time
            EventId = $eventId
            Servico = $svc
            Mensagem = $eventDesc
            TraceId = $log.TraceId
        }
    }
    
    $logTable | Format-Table -AutoSize -Wrap
}
else {
    Write-Host "Nenhum log encontrado.`n" -ForegroundColor Yellow
    Write-Host "OBSERVACAO:" -ForegroundColor Cyan
    Write-Host "  - Verifique se o TraceId esta correto (32 caracteres hexadecimais)" -ForegroundColor Gray
    Write-Host "  - Logs podem ter expirado se o TraceId for muito antigo" -ForegroundColor Gray
    Write-Host "  - Aguarde alguns segundos se a transacao for muito recente`n" -ForegroundColor Gray
}

# TABELA 2: Timeline baseada em Spans
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host "  TIMELINE BASEADA EM SPANS" -ForegroundColor Cyan
Write-Host "============================================================`n" -ForegroundColor Cyan

if ($spans.Count -gt 0) {
    $spanTable = @()
    
    foreach ($span in $spans) {
        $time = $span.StartTime.ToString("HH:mm:ss.fff")
        $svc = $span.ServiceName -replace "ExpenseManager\.", ""
        $dur = "$($span.DurationMs)ms"
        
        $spanTable += [PSCustomObject]@{
            "Span Name" = $span.SpanName
            Servico = $svc
            Start = $time
            Duration = $dur
            Status = $span.Status
        }
    }
    
    $spanTable | Format-Table -AutoSize
}
else {
    Write-Host "Nenhum span encontrado.`n" -ForegroundColor Yellow
    
    # Se ha logs mas nao spans, provavelmente o trace expirou
    if ($logs.Count -gt 0) {
        Write-Host "OBSERVACAO:" -ForegroundColor Cyan
        Write-Host "  - Logs foram encontrados, mas spans nao" -ForegroundColor Gray
        Write-Host "  - Isso geralmente indica que o trace expirou no Tempo" -ForegroundColor Gray
        Write-Host "  - Traces tem retencao menor que logs (tipicamente 1-2 horas)" -ForegroundColor Gray
        Write-Host "  - Para ver spans, use um TraceId mais recente`n" -ForegroundColor Gray
    }
}

# TABELA 3: Metricas Correlacionadas
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host "  METRICAS CORRELACIONADAS" -ForegroundColor Cyan
Write-Host "============================================================`n" -ForegroundColor Cyan

if ($logs.Count -gt 0 -or $spans.Count -gt 0) {
    if ($logs.Count -gt 0) {
        $timeSpan = ($logs[-1].Timestamp - $logs[0].Timestamp).TotalSeconds
        $timeSpanStr = [math]::Round($timeSpan, 2).ToString()
        Write-Host "Durante o periodo da transacao (" -NoNewline -ForegroundColor Gray
        Write-Host $timeSpanStr -NoNewline -ForegroundColor White
        Write-Host "s):`n" -ForegroundColor Gray
    }
    
    $analysis = @()
    
    # Contar eventos
    $submittedCount = ($logs | Where-Object { $_.EventId -eq "1001" }).Count
    if ($submittedCount -gt 0) {
        $analysis += "- expensemanager_expenses_submitted_total: +$submittedCount"
    }
    
    $validatedLogs = $logs | Where-Object { $_.EventId -eq "1002" }
    if ($validatedLogs.Count -gt 0) {
        $analysis += "- expensemanager_expenses_validated_total{valid=`"true`"}: +$($validatedLogs.Count)"
    }
    
    $approvedLogs = $logs | Where-Object { $_.EventId -eq "3001" }
    if ($approvedLogs.Count -gt 0) {
        $analysis += "- expensemanager_expenses_approved_total: +$($approvedLogs.Count)"
    }
    
    # Duracao de spans
    $validationSpan = $spans | Where-Object { $_.SpanName -match "Validate" } | Select-Object -First 1
    if ($validationSpan) {
        $analysis += "- expensemanager_validation_duration_bucket: Registrou latencia aprox. $($validationSpan.DurationMs)ms"
    }
    
    $riskSpan = $spans | Where-Object { $_.SpanName -match "Risk" } | Select-Object -First 1
    if ($riskSpan) {
        $analysis += "- expensemanager_risk_analysis_duration_bucket: Registrou latencia aprox. $($riskSpan.DurationMs)ms"
    }
    
    if ($analysis.Count -gt 0) {
        foreach ($item in $analysis) {
            Write-Host $item -ForegroundColor Green
        }
    }
    else {
        Write-Host "Nenhuma metrica correlacionada." -ForegroundColor Yellow
    }
}
else {
    Write-Host "Sem dados para correlacionar metricas." -ForegroundColor Yellow
}

# Resumo
Write-Host "`n============================================================" -ForegroundColor Cyan
Write-Host "  RESUMO DE CORRELACAO" -ForegroundColor Cyan
Write-Host "============================================================`n" -ForegroundColor Cyan

Write-Host "TraceId: $TraceId" -ForegroundColor Gray
Write-Host "Logs encontrados: $($logs.Count)" -ForegroundColor Gray
Write-Host "Spans encontrados: $($spans.Count)" -ForegroundColor Gray

if ($logs.Count -gt 0) {
    $services = $logs | Select-Object -ExpandProperty ServiceName -Unique | Sort-Object
    Write-Host "`nServicos envolvidos:" -ForegroundColor Gray
    foreach ($svc in $services) {
        $svcShort = $svc -replace "ExpenseManager\.", ""
        $count = ($logs | Where-Object { $_.ServiceName -eq $svc }).Count
        Write-Host "  - $svcShort ($count eventos)" -ForegroundColor Green
    }
}

# Sugestoes se nao encontrou dados
if ($logs.Count -eq 0 -and $spans.Count -eq 0) {
    Write-Host "`n============================================================" -ForegroundColor Yellow
    Write-Host "  NENHUM DADO ENCONTRADO - SUGESTOES" -ForegroundColor Yellow
    Write-Host "============================================================`n" -ForegroundColor Yellow
    
    Write-Host "Para obter um TraceId valido, execute:" -ForegroundColor Gray
    Write-Host ""
    Write-Host "  Opcao 1 - Teste automatizado:" -ForegroundColor Cyan
    Write-Host "    .\Test-TraceCorrelation.ps1" -ForegroundColor White
    Write-Host ""
    Write-Host "  Opcao 2 - Buscar TraceId manualmente:" -ForegroundColor Cyan
    Write-Host '    $result = Invoke-RestMethod "http://localhost:3100/loki/api/v1/query_range?query=%7Bservice_name%3D%22ExpenseManager.SubmissionApi%22%7D%20%7C%20json%20%7C%20EventId%3D%221001%22&limit=1"' -ForegroundColor White
    Write-Host '    $traceId = ($result.data.result[0].values[0][1] | ConvertFrom-Json).traceid' -ForegroundColor White
    Write-Host '    .\Get-TraceCorrelation.ps1 -TraceId $traceId' -ForegroundColor White
    Write-Host ""
}

Write-Host "`n============================================================`n" -ForegroundColor Cyan
