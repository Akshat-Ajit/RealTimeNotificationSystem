<#
Deletes the Azure demo resource group for this project.

Use this after testing the cloud deployment so Azure SQL / Managed Redis do not
continue consuming trial credit.
#>

param(
    [string]$ResourceGroup = "rg-realtime-notifications"
)

$ErrorActionPreference = "Stop"

if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
    throw "Azure CLI was not found. Install it first, then run this script again."
}

Write-Host "This will delete resource group '$ResourceGroup' and all project Azure resources inside it."
Write-Host "That includes App Service, Azure SQL Database, and Azure Managed Redis."

az group delete --name $ResourceGroup --yes

if ($LASTEXITCODE -ne 0) {
    throw "Azure cleanup failed."
}

Write-Host "Cleanup complete. Project Azure resources were deleted."
