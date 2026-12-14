param([Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Environment)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    dotnet run -- connect --env $Environment
    if ($LASTEXITCODE -ne 0) { throw 'Unable to verify identity' }
} finally { Pop-Location }
