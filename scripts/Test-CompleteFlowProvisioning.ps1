[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Environment,
    [Parameter(Mandatory)][guid]$ExpectedOrganization,
    [Parameter(Mandatory)][guid]$ExpectedEnvironment,
    [switch]$AuthorizeSandboxWrite
)
& (Join-Path $PSScriptRoot 'Test-ConnectionProvisioning.ps1') @PSBoundParameters -Schema 'schemas/flows-with-connections.yaml'
