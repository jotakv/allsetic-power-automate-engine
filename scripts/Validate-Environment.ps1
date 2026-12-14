param(
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Environment,
    [ValidatePattern('^[a-zA-Z][a-zA-Z0-9_]+$')][string]$Solution='CaseFlow',
    [string]$Schema='schemas/flows.yaml'
)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & ./scripts/Test-Connection.ps1 -Environment $Environment
    foreach ($operation in 'validate','inspect-solution','check-dependencies','plan') {
        $target = if ($operation -eq 'inspect-solution') { $Solution } else { $Schema }
        dotnet run --no-build -- $operation $target --env $Environment
        if ($LASTEXITCODE -ne 0) { throw "Failed $operation" }
    }
} finally { Pop-Location }
