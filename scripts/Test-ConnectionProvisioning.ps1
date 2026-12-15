# PowerShell 7. Use a disposable DEV solution and a reviewed v2 schema.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Environment,
    [Parameter(Mandatory)][guid]$ExpectedOrganization,
    [Parameter(Mandatory)][guid]$ExpectedEnvironment,
    [string]$Schema='schemas/runtime-only.yaml',
    [switch]$AuthorizeSandboxWrite
)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    if ($Environment -eq 'local') {throw 'Use a named sandbox'}
    $file = "environments/$Environment.local.json"
    $settings = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json
    if ([guid]$settings.Dataverse.OrganizationId -ne $ExpectedOrganization -or
        [guid]$settings.PowerPlatform.EnvironmentId -ne $ExpectedEnvironment -or
        $settings.Execution.EnvironmentType -ne 'Development') {throw 'Wrong target'}
    dotnet build -c Release
    if ($LASTEXITCODE) {throw 'Build failed'}
    function Invoke-ConnectionCheck([string]$Operation,[switch]$JsonOutput) {
        $parameters = @($Operation,$Schema,'--env',$Environment)
        if ($JsonOutput) { $parameters += '--json' }
        $result = & dotnet run --no-build -c Release -- @parameters
        if ($LASTEXITCODE) {throw "Failed $Operation"}
        if ($JsonOutput) {return ($result -join "`n" | ConvertFrom-Json)}
        $result | ForEach-Object { Write-Host $_ }
    }
    Invoke-ConnectionCheck validate
    $plan = Invoke-ConnectionCheck plan -JsonOutput
    if (!$plan.connections) {throw 'Use a v2 schema with connections'}
    $plan | ConvertTo-Json -Depth 10
    if (!$AuthorizeSandboxWrite) {return}
    if (@($plan.references + $plan.flows | Where-Object { $_.status -notin @('CREATE','NO CHANGE') }).Count) {
        throw 'Only new or unchanged components allowed'
    }
    Invoke-ConnectionCheck apply
    Invoke-ConnectionCheck verify
    $again = Invoke-ConnectionCheck plan -JsonOutput
    if (!$again.dependenciesReady -or @($again.references + $again.flows | Where-Object { $_.status -ne 'NO CHANGE' }).Count) {
        throw 'Second plan is not stable'
    }
    Invoke-ConnectionCheck apply
    Invoke-ConnectionCheck verify
} finally { Pop-Location }
