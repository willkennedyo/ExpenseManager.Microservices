# Configurações
$GrafanaUrl = "http://localhost:3000"
$BackupDir = "./dashboards/backup_$(Get-Date -Format 'yyyyMMdd_HHmm')"

# Cria diretório de backup se não existir
if (!(Test-Path -Path $BackupDir)) {
    New-Item -ItemType Directory -Path $BackupDir | Out-Null
}

Write-Host "Iniciando backup dos dashboards de $GrafanaUrl para $BackupDir..." -ForegroundColor Cyan

# 1. Buscar todos os UIDs dos dashboards
try {
    # Nota: Como o acesso anônimo de Admin está ativado no docker-compose, não é necessário cabeçalho de Auth
    $SearchResponse = Invoke-RestMethod -Uri "$GrafanaUrl/api/search" -Method Get
    
    if ($SearchResponse.Count -eq 0) {
        Write-Host "Nenhum dashboard encontrado." -ForegroundColor Yellow
        exit
    }

    foreach ($Item in $SearchResponse) {
        if ($Item.type -eq "dash-db") {
            $Uid = $Item.uid
            $Title = $Item.title
            
            # 2. Buscar o JSON completo de cada dashboard
            $DashboardFull = Invoke-RestMethod -Uri "$GrafanaUrl/api/dashboards/uid/$Uid" -Method Get
            
            # Remover metadados que não devem ser versionados (ex: ID interno do banco)
            $JsonContent = $DashboardFull.dashboard
            $JsonContent.id = $null 
            
            # Sanitizar nome do arquivo
            $FileName = $Title -replace '[\\/:*?"<>|]', '_'
            $FilePath = "$BackupDir\$FileName.json"
            
            # Salvar em arquivo
            $JsonContent | ConvertTo-Json -Depth 100 | Set-Content -Path $FilePath -Encoding UTF8
            Write-Host "Dashboard salvo: $Title ($Uid)" -ForegroundColor Green
        }
    }
    
    Write-Host "Backup concluído com sucesso." -ForegroundColor Cyan
}
catch {
    Write-Host "Erro ao conectar ao Grafana. Verifique se o container está rodando." -ForegroundColor Red
    Write-Host $_.Exception.Message
}