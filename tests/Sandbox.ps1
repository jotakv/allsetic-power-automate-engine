param(
    [Parameter(Mandatory)][string]$Environment,
    [Parameter(Mandatory)][string]$ExpectedOrganization,
    [switch]$TestUpdate,
    [switch]$AuthorizeSandboxWrite,
    [switch]$TestActivation
)
$ErrorActionPreference = 'Stop'
if (!$AuthorizeSandboxWrite) { throw 'Explicit sandbox authorization required' }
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
if ($TestUpdate) {
    $source = Get-Content 'schemas/flows.yaml' -Raw
    if ($source -notmatch 'top: 1\b' -or $source -notmatch 'allowUpdate: false') { throw 'Use the original sample parameters' }
    $temp = New-TemporaryFile
    try {
        $editable = $source.Replace('allowUpdate: false','allowUpdate: true')
        foreach ($schema in @($editable.Replace('top: 1','top: 2'),$editable)) {
            Set-Content -LiteralPath $temp.FullName -Value $schema
            if ((Invoke-FlowEngine diff $temp.FullName) -notmatch 'ListAccounts UPDATE ') {throw 'Unexpected diff'}
            dotnet run -c Release --no-build -- apply $temp.FullName --approve-updates --env $Environment
            if ($LASTEXITCODE -ne 0) { throw 'Check workflow and restore the original top if needed' }
            Invoke-FlowEngine verify $temp.FullName | Out-Null
        }
    } finally { Remove-Item -LiteralPath $temp.FullName }
}
if ($TestActivation) {
    try {
        Invoke-FlowEngine enable ListAccounts | Out-Null
        dotnet run -c Release --no-build -- verify schemas/flows.yaml --env $Environment --expect-enabled
        if ($LASTEXITCODE -ne 0) { throw 'Activation not confirmed' }
    }
    finally { Invoke-FlowEngine disable ListAccounts | Out-Null }
    Invoke-FlowEngine verify | Out-Null
}
