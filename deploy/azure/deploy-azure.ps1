<#
Purpose:
Creates Azure resources for this project and deploys the ASP.NET Core API to Azure App Service.

Architecture stays the same:
API on Azure App Service -> Azure SQL Database -> Azure Managed Redis -> background worker -> SignalR.

Prerequisites:
- Azure CLI installed
- Run: az login
- Run from the repository root or pass paths carefully
#>

param(
    [string]$ResourceGroup = "rg-realtime-notifications",
    [string]$Location = "centralindia",
    [string]$AppName = "rt-notifications-api",
    [string]$AppServicePlan = "asp-rt-notifications",
    [string]$SqlServerName = "sql-rt-notifications",
    [string]$SqlDatabaseName = "NotificationsDb",
    [string]$SqlAdminUser = "sqladminuser",
    [string]$SqlAdminPassword,
    [string]$RedisName = "redis-rt-notifications",
    [string]$RedisSku = "Balanced_B0",
    [string]$AppRuntime = "DOTNETCORE:9.0",
    [switch]$AllowPaidResources
)

$ErrorActionPreference = "Stop"

if (-not $AllowPaidResources) {
    throw @"
This deployment creates Azure resources that can consume credit or create charges:
- Azure App Service plan
- Azure SQL Database
- Azure Managed Redis

There is no complete free-only Azure deployment for this exact architecture because the Redis-compatible managed service is not free.

To run anyway using Azure credit, add:
  -AllowPaidResources

For a free local demo, keep using:
  docker compose up --build
"@
}

function ConvertTo-PlainText {
    param([Security.SecureString]$SecureValue)

    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($SecureValue)
    try {
        [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    }
}

function Invoke-Az {
    param(
        [Parameter(ValueFromRemainingArguments = $true)]
        [string[]]$Arguments
    )

    & az @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Azure CLI command failed: az $($Arguments -join ' ')"
    }
}

if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
    throw "Azure CLI was not found. Install it first, then run 'az login'."
}

Invoke-Az account show | Out-Null

if ([string]::IsNullOrWhiteSpace($SqlAdminPassword)) {
    $securePassword = Read-Host "Enter Azure SQL admin password" -AsSecureString
    $SqlAdminPassword = ConvertTo-PlainText $securePassword
}

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$artifactsDir = Join-Path $repoRoot "artifacts"
$publishDir = Join-Path $artifactsDir "publish"
$zipPath = Join-Path $artifactsDir "realtime-notifications-api.zip"

New-Item -ItemType Directory -Force -Path $artifactsDir | Out-Null

Write-Host "Creating resource group..."
Invoke-Az group create `
    --name $ResourceGroup `
    --location $Location `
    --output table

Write-Host "Creating Azure SQL Server..."
Invoke-Az sql server create `
    --resource-group $ResourceGroup `
    --location $Location `
    --name $SqlServerName `
    --admin-user $SqlAdminUser `
    --admin-password $SqlAdminPassword `
    --output table

Write-Host "Allowing Azure services to reach Azure SQL..."
Invoke-Az sql server firewall-rule create `
    --resource-group $ResourceGroup `
    --server $SqlServerName `
    --name AllowAzureServices `
    --start-ip-address 0.0.0.0 `
    --end-ip-address 0.0.0.0 `
    --output table

Write-Host "Creating Azure SQL Database..."
Invoke-Az sql db create `
    --resource-group $ResourceGroup `
    --server $SqlServerName `
    --name $SqlDatabaseName `
    --service-objective Basic `
    --output table

Write-Host "Creating Azure Managed Redis..."
Invoke-Az redisenterprise create `
    --resource-group $ResourceGroup `
    --location $Location `
    --cluster-name $RedisName `
    --sku $RedisSku `
    --client-protocol Encrypted `
    --clustering-policy NoCluster `
    --access-keys-auth Enabled `
    --public-network-access Enabled `
    --output table

$redisKey = Invoke-Az redisenterprise database list-keys `
    --resource-group $ResourceGroup `
    --cluster-name $RedisName `
    --query primaryKey `
    --output tsv

$redisHost = Invoke-Az redisenterprise show `
    --resource-group $ResourceGroup `
    --cluster-name $RedisName `
    --query hostName `
    --output tsv

$redisPort = Invoke-Az redisenterprise database show `
    --resource-group $ResourceGroup `
    --cluster-name $RedisName `
    --query port `
    --output tsv

$sqlConnectionString = "Server=tcp:$SqlServerName.database.windows.net,1433;Initial Catalog=$SqlDatabaseName;Persist Security Info=False;User ID=$SqlAdminUser;Password=$SqlAdminPassword;MultipleActiveResultSets=False;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"
$redisConnectionString = "$redisHost`:$redisPort,password=$redisKey,ssl=True,abortConnect=False"

Write-Host "Creating App Service plan..."
Invoke-Az appservice plan create `
    --resource-group $ResourceGroup `
    --location $Location `
    --name $AppServicePlan `
    --is-linux `
    --sku B1 `
    --output table

Write-Host "Creating Azure App Service..."
Invoke-Az webapp create `
    --resource-group $ResourceGroup `
    --plan $AppServicePlan `
    --name $AppName `
    --runtime $AppRuntime `
    --output table

Write-Host "Enabling WebSockets for SignalR..."
Invoke-Az webapp config set `
    --resource-group $ResourceGroup `
    --name $AppName `
    --web-sockets-enabled true `
    --always-on true `
    --output table

Write-Host "Configuring App Service application settings..."
Invoke-Az webapp config appsettings set `
    --resource-group $ResourceGroup `
    --name $AppName `
    --settings `
        "ASPNETCORE_ENVIRONMENT=Production" `
        "ConnectionStrings__SqlServer=$sqlConnectionString" `
        "ConnectionStrings__Redis=$redisConnectionString" `
        "Database__CreateDatabaseOnStartup=false" `
        "Queue__Name=notifications:queue" `
        "Retry__MaxAttempts=3" `
        "Retry__BaseDelaySeconds=2" `
    --output table

Write-Host "Publishing application..."
dotnet publish $repoRoot -c Release -o $publishDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed."
}

if (Test-Path $zipPath) {
    Remove-Item $zipPath -Force
}

Compress-Archive -Path (Join-Path $publishDir "*") -DestinationPath $zipPath -Force

Write-Host "Deploying zip package to Azure App Service..."
Invoke-Az webapp deployment source config-zip `
    --resource-group $ResourceGroup `
    --name $AppName `
    --src $zipPath `
    --output table

Write-Host "Deployment complete."
Write-Host "App URL: https://$AppName.azurewebsites.net"
Write-Host "Health check: https://$AppName.azurewebsites.net/health"
