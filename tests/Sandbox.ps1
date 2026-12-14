param(
    [Parameter(Mandatory)][string]$Environment,
    [Parameter(Mandatory)][string]$ExpectedOrganization,
    [switch]$TestActivation
)
$ErrorActionPreference = 'Stop'
if ($Environment -notmatch '^[a-zA-Z0-9_-]+$' -or $Environment -eq 'local') {throw 'Use a named sandbox'}
$config = Get-Content "environments/$Environment.local.json" -Raw | ConvertFrom-Json
if ([guid]$config.Dataverse.OrganizationId -ne [guid]$ExpectedOrganization) {throw 'Sandbox mismatch'}
function Invoke-FlowEngine([string]$Command,[string]$Target='schemas/flows.yaml') {
    $result = & dotnet run -c Release --no-build -- $Command $Target --env $Environment
    if ($LASTEXITCODE -ne 0) {throw "Failed $Command"}
    $result | ForEach-Object { Write-Host $_ }
    return $result -join "`n"
}
dotnet build -c Release
if ($LASTEXITCODE -ne 0) {throw 'Build failed'}
if ((Invoke-FlowEngine validate) -notmatch 'Valid offline: 1 flow') {throw 'Use the single fixture'}
if ((Invoke-FlowEngine plan) -notmatch 'ListAccounts CREATE ') {throw 'Use a fresh dedicated sandbox fixture'}
Invoke-FlowEngine apply | Out-Null
Invoke-FlowEngine verify | Out-Null
if ((Invoke-FlowEngine apply) -notmatch 'ListAccounts NO CHANGE .*state=0') {throw 'Second apply drift'}
if ($TestActivation) {
    try { Invoke-FlowEngine enable ListAccounts | Out-Null }
    finally { Invoke-FlowEngine disable ListAccounts | Out-Null }
    Invoke-FlowEngine verify | Out-Null
}
