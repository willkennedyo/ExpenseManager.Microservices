<#
.SYNOPSIS
    Script de teste para validar Get-TraceCorrelation.ps1

.DESCRIPTION
    Este script submete uma despesa de teste, aguarda o processamento,
    e executa Get-TraceCorrelation.ps1 com o TraceId obtido.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory=$false)]
    [string]$SubmissionApiUrl = "http://localhost:5001",
    
    [Parameter(Mandatory=$false)]
    [string]$LokiUrl = "http://localhost:3100",
    
    [Parameter(Mandatory=$false)]
    [int]$WaitSeconds = 20
)

$ErrorActionPreference = "Stop"

# Cores
$ColorSuccess = "Green"
$ColorInfo = "Cyan"
$ColorWarning = "Yellow"
$ColorError = "Red"

function Write-Step {
    param([string]$Message, [string]$Color = "Cyan")
    Write-Host "`n>> $Message" -ForegroundColor $Color
}

function Write-Success {
    param([string]$Message)
    Write-Host "  [OK] $Message" -ForegroundColor $ColorSuccess
}

function Write-Info {
    param([string]$Message)
    Write-Host "  $Message" -ForegroundColor $ColorInfo
}

function Write-Warn {
    param([string]$Message)
    Write-Host "  [WARN] $Message" -ForegroundColor $ColorWarning
}

function Write-Err {
    param([string]$Message)
    Write-Host "  [ERROR] $Message" -ForegroundColor $ColorError
}

Write-Host "`n============================================================" -ForegroundColor Cyan
Write-Host "  TESTE DE CORRELACAO - LABORATORIO D.4" -ForegroundColor Cyan
Write-Host "============================================================`n" -ForegroundColor Cyan

# Passo 1: Verificar infraestrutura
Write-Step "Verificando infraestrutura..."

# Verificar SubmissionApi
try {
    $null = Invoke-WebRequest -Uri "$SubmissionApiUrl/health" -Method Get -TimeoutSec 5 -UseBasicParsing
    Write-Success "SubmissionApi esta rodando"
}
catch {
    Write-Err "SubmissionApi nao esta acessivel em $SubmissionApiUrl"
    Write-Err "Certifique-se de que 'docker-compose up' esta rodando"
    exit 1
}

# Verificar Loki
try {
    $null = Invoke-WebRequest -Uri "$LokiUrl/metrics" -Method Get -TimeoutSec 5 -UseBasicParsing
    Write-Success "Loki esta rodando"
}
catch {
    Write-Err "Loki nao esta acessivel em $LokiUrl"
    exit 1
}

# Passo 2: Submeter despesa de teste
Write-Step "Submetendo despesa de teste..."

$expenseData = @{
    userId = "test-correlation-user"
    amount = 275.00
    category = "Food"
    description = "Correlation test expense - $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
} | ConvertTo-Json

try {
    $response = Invoke-RestMethod -Uri "$SubmissionApiUrl/api/expenses" `
        -Method Post `
        -Body $expenseData `
        -ContentType "application/json" `
        -ErrorAction Stop
    
    $expenseId = $response.id
    Write-Success "Despesa criada com ExpenseId: $expenseId"
}
catch {
    Write-Err "Falha ao submeter despesa: $_"
    exit 1
}

# Passo 3: Aguardar processamento
Write-Step "Aguardando processamento completo ($WaitSeconds segundos)..."

for ($i = 1; $i -le $WaitSeconds; $i++) {
    $percent = [math]::Round(($i / $WaitSeconds) * 100)
    Write-Progress -Activity "Aguardando processamento" -Status "$percent% completo" -PercentComplete $percent
    Start-Sleep -Seconds 1
}
Write-Progress -Activity "Aguardando processamento" -Completed

Write-Success "Processamento deve estar concluido"

# Passo 4: Buscar TraceId no Loki
Write-Step "Buscando TraceId no Loki para ExpenseId: $expenseId..."

Add-Type -AssemblyName System.Web

$query = "{service_name=`"ExpenseManager.SubmissionApi`"} | json | EventId=`"1001`" | ExpenseId=`"$expenseId`""
$encodedQuery = [System.Web.HttpUtility]::UrlEncode($query)

$end = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$start = $end - 3600  # 1 hora atras

$lokiQuery = "$LokiUrl/loki/api/v1/query_range?query=$encodedQuery&start=${start}000000000&end=${end}000000000&limit=10"

try {
    $lokiResponse = Invoke-RestMethod -Uri $lokiQuery -Method Get -ContentType "application/json"
    
    if ($lokiResponse.status -eq "success" -and $lokiResponse.data.result.Count -gt 0) {
        $logLine = $lokiResponse.data.result[0].values[0][1]
        $logJson = $logLine | ConvertFrom-Json
        $traceId = $logJson.traceid
        
        Write-Success "TraceId encontrado: $traceId"
    }
    else {
        Write-Warn "Nenhum log encontrado ainda. Aguarde mais alguns segundos e tente novamente."
        Write-Info "Voce pode executar manualmente:"
        Write-Info "  .\Get-TraceCorrelation.ps1 -TraceId <TRACE_ID>"
        exit 0
    }
}
catch {
    Write-Err "Erro ao buscar TraceId: $_"
    exit 1
}

# Passo 5: Executar Get-TraceCorrelation.ps1
Write-Step "Executando Get-TraceCorrelation.ps1..."

$scriptPath = Join-Path $PSScriptRoot "Get-TraceCorrelation.ps1"

if (-not (Test-Path $scriptPath)) {
    Write-Err "Script Get-TraceCorrelation.ps1 nao encontrado em: $scriptPath"
    exit 1
}

try {
    & $scriptPath -TraceId $traceId
    Write-Host "`n" -NoNewline
    Write-Success "Teste concluido com sucesso!"
    Write-Info "TraceId usado: $traceId"
    Write-Info "ExpenseId: $expenseId"
}
catch {
    Write-Err "Erro ao executar Get-TraceCorrelation.ps1: $_"
    exit 1
}

Write-Host "`n============================================================" -ForegroundColor Green
Write-Host "  [OK] VALIDACAO CONCLUIDA" -ForegroundColor Green
Write-Host "============================================================`n" -ForegroundColor Green
