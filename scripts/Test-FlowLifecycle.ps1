param(
    [Parameter(Mandatory)][string]$Environment,
    [Parameter(Mandatory)][guid]$ExpectedOrganization,
    [switch]$TestActivation,
    [switch]$TestUpdate,
    [switch]$AuthorizeSandboxWrite
)
$ErrorActionPreference = 'Stop'
if (!$AuthorizeSandboxWrite) {throw 'Use Validate-Environment.ps1 for read-only checks'}
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & ./scripts/Validate-Environment.ps1 -Environment $Environment
    & ./tests/Sandbox.ps1 @PSBoundParameters
} finally { Pop-Location }
