# Ejecuta las suites deterministas del proyecto. Uso:
#   .\tests\run-all.ps1
#   .\tests\run-all.ps1 -IncludeDatabase   (requiere DOCUSEARCH_TEST_CONNECTION y SQL Server)
[CmdletBinding()]
param(
    [switch]$IncludeDatabase
)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'DocuSearch.Checks.csproj'
$failed = [System.Collections.Generic.List[string]]::new()

# --all agrupa las suites deterministas que siguen en tests/Program.cs (base, login, RAG,
# LangGraph, MCP, gobernanza y consumo de IA) en una sola ejecución.
Write-Host "`n=== Suites deterministas (--all) ===" -ForegroundColor Cyan
& dotnet run --project $project -c Debug -- --all
if ($LASTEXITCODE -ne 0) { $failed.Add('Suites deterministas (--all)') }

Write-Host "`n=== Pruebas xUnit ===" -ForegroundColor Cyan
& dotnet test --project (Join-Path $PSScriptRoot 'DocuSearch.Tests\DocuSearch.Tests.csproj') -c Debug
if ($LASTEXITCODE -ne 0) { $failed.Add('xUnit') }

if ($IncludeDatabase) {
    if ([string]::IsNullOrWhiteSpace($env:DOCUSEARCH_TEST_CONNECTION)) {
        Write-Warning 'DOCUSEARCH_TEST_CONNECTION no está definido; se omite la integración con SQL Server.'
    }
    else {
        Write-Host "`n=== Integración SQL Server (--database) ===" -ForegroundColor Cyan
        & dotnet run --project $project -c Debug --no-build -- --database
        if ($LASTEXITCODE -ne 0) { $failed.Add('SQL Server (--database)') }
    }
}

if ($failed.Count -gt 0) {
    Write-Error ("Suites con fallos: " + ($failed -join ', '))
    exit 1
}

Write-Host "`nTodas las suites ejecutadas pasaron." -ForegroundColor Green
