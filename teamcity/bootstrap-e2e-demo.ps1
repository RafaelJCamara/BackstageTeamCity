param(
  [string] $Token,
  [string] $ServerUrl,
  [string] $RepositoryUrl = 'https://github.com/RafaelJCamara/teamcity-e2e-demo.git',
  [switch] $QueueValidationBuilds
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Token) {
  $envFile = Join-Path $root '.env'
  foreach ($line in Get-Content -LiteralPath $envFile) {
    if ($line -match '^\s*(TEAMCITY_TOKEN|TEAMCITY_URL)\s*=\s*(.*?)\s*$') {
      $name = $Matches[1]; $value = $Matches[2]
      if ($value.Length -ge 2 -and (($value.StartsWith('"') -and $value.EndsWith('"')) -or ($value.StartsWith("'") -and $value.EndsWith("'")))) { $value = $value.Substring(1, $value.Length - 2) }
      if ($name -eq 'TEAMCITY_TOKEN') { $Token = $value } else { $ServerUrl = $value }
    }
  }
}
if (-not $ServerUrl) { $ServerUrl = 'http://localhost:8111' }
if (-not $Token) { throw 'TEAMCITY_TOKEN is required in .env or via -Token.' }
$ServerUrl = $ServerUrl.TrimEnd('/')
$headers = @{ Authorization = "Bearer $Token"; Accept = 'application/json' }

function Invoke-TeamCity {
  param([string] $Path, [string] $Method = 'GET', [object] $Body, [string] $ContentType = 'application/json')
  $requestHeaders = @{ Authorization = $headers.Authorization; Accept = if ($ContentType -eq 'text/plain') { 'text/plain' } else { 'application/json' } }
  $request = @{ Uri = "$ServerUrl$Path"; Method = $Method; Headers = $requestHeaders; ErrorAction = 'Stop' }
  if ($null -ne $Body) { $request.ContentType = $ContentType; $request.Body = if ($ContentType -eq 'application/json') { $Body | ConvertTo-Json -Depth 20 -Compress } else { [string]$Body } }
  try { Invoke-RestMethod @request } catch { throw "TeamCity $Method $Path failed: $($_.Exception.Message)" }
}

function Test-TeamCityResource { param([string]$Path) try { $null = Invoke-TeamCity -Path $Path; return $true } catch { if ($_.Exception.Message -match '404|Not Found') { return $false }; throw } }

$projectId = 'E2E_Demo'
$buildTypeId = 'E2E_Demo_Automated_Tests'
if (-not (Test-TeamCityResource "/app/rest/projects/id:$projectId")) {
  $null = Invoke-TeamCity -Path '/app/rest/projects' -Method POST -Body @{ id = $projectId; name = 'E2E Demo'; parentProject = @{ locator = 'id:_Root' } }
}
if (-not (Test-TeamCityResource "/app/rest/buildTypes/id:$buildTypeId")) {
  $null = Invoke-TeamCity -Path "/app/rest/projects/id:$projectId/buildTypes" -Method POST -Body @{ id = $buildTypeId; name = 'E2E Demo - Automated Tests' }
}

$stepResponse = Invoke-TeamCity -Path "/app/rest/buildTypes/id:$buildTypeId/steps"
if (-not $stepResponse.step -or $stepResponse.step.Count -eq 0) {
  $names = @('dotnet restore', 'dotnet build', 'dotnet test')
  $scripts = @('dotnet restore TeamCityE2EDemo.sln', 'dotnet build TeamCityE2EDemo.sln --no-restore', 'dotnet test TeamCityE2EDemo.sln --no-build --logger "trx;LogFileName=e2e-tests.trx" --results-directory ./TestResults')
  for ($i = 0; $i -lt $names.Count; $i++) {
    $null = Invoke-TeamCity -Path "/app/rest/buildTypes/id:$buildTypeId/steps" -Method POST -Body @{
      name = $names[$i]; type = 'simpleRunner'; executionMode = 'DEFAULT';
      properties = @{ property = @(
        @{ name = 'use.custom.script'; value = 'true' },
        @{ name = 'script.content'; value = $scripts[$i] }
      ) }
    }
  }
}
$testStep = $stepResponse.step | Where-Object name -eq 'dotnet test' | Select-Object -First 1
$testScript = 'dotnet test TeamCityE2EDemo.sln --no-build --logger "trx;LogFileName=e2e-tests.trx" --results-directory ./TestResults; test_exit=$?; echo "##teamcity[importData type=''mstest'' path=''TestResults/e2e-tests.trx'']"; exit "$test_exit"'
$null = Invoke-TeamCity -Path "/app/rest/buildTypes/id:$buildTypeId/steps/$($testStep.id)/parameters/script.content" -Method PUT -Body $testScript -ContentType 'text/plain'

$null = Invoke-TeamCity -Path "/app/rest/buildTypes/id:$buildTypeId/parameters/env.DEMO_FAIL_TEST/value" -Method PUT -Body 'false' -ContentType 'text/plain'
$null = Invoke-TeamCity -Path "/app/rest/buildTypes/id:$buildTypeId/settings/artifactRules" -Method PUT -Body 'TestResults/**/*.trx' -ContentType 'text/plain'

$features = Invoke-TeamCity -Path "/app/rest/buildTypes/id:$buildTypeId/features"
$xmlReportFeature = $features.feature | Where-Object type -eq 'xml-report-plugin' | Select-Object -First 1
$xmlReport = @{
  type = 'xml-report-plugin'; properties = @{ property = @(
    @{ name = 'xmlReportParsing.reportType'; value = 'mstest' },
    @{ name = 'xmlReportParsing.item.name'; value = 'e2e-tests' },
    @{ name = 'xmlReportParsing.item.path'; value = '+:TestResults/**/*.trx' }
  ) }
}
if ($xmlReportFeature) {
  $null = Invoke-TeamCity -Path "/app/rest/buildTypes/id:$buildTypeId/features/$($xmlReportFeature.id)/parameters/xmlReportParsing.item.path" -Method PUT -Body '+:TestResults/**/*.trx' -ContentType 'text/plain'
} else {
  $null = Invoke-TeamCity -Path "/app/rest/buildTypes/id:$buildTypeId/features" -Method POST -Body $xmlReport
}
if (-not ($features.feature | Where-Object type -eq 'vcsTrigger')) {
  $null = Invoke-TeamCity -Path "/app/rest/buildTypes/id:$buildTypeId/features" -Method POST -Body @{ type = 'vcsTrigger'; properties = @{ property = @(@{ name = 'quietPeriodMode'; value = 'DO_NOT_USE' }) } }
}

$vcsRootId = 'E2E_Demo_GitHub'
if (-not (Test-TeamCityResource "/app/rest/vcs-roots/id:$vcsRootId")) {
  $null = Invoke-TeamCity -Path '/app/rest/vcs-roots' -Method POST -Body @{
    id = $vcsRootId; name = 'teamcity-e2e-demo GitHub'; project = @{ id = $projectId }; vcsName = 'jetbrains.git';
    properties = @{ property = @(
      @{ name = 'url'; value = $RepositoryUrl },
      @{ name = 'branch'; value = 'refs/heads/main' },
      @{ name = 'authMethod'; value = 'ANONYMOUS' }
    ) }
  }
}
$entries = Invoke-TeamCity -Path "/app/rest/buildTypes/id:$buildTypeId/vcs-root-entries"
if (-not ($entries.'vcs-root-entry' | Where-Object { $_.'vcs-root'.id -eq $vcsRootId })) {
  $null = Invoke-TeamCity -Path "/app/rest/buildTypes/id:$buildTypeId/vcs-root-entries" -Method POST -Body @{
    id = $vcsRootId; 'vcs-root' = @{ id = $vcsRootId }
  }
}

Write-Output "Configured TeamCity project $projectId and build configuration $buildTypeId."
Write-Output "GitHub VCS root: $RepositoryUrl; XML reports and TRX artifacts enabled; VCS trigger enabled."
if ($QueueValidationBuilds) {
  foreach ($fail in @('false', 'true')) {
    $queued = Invoke-TeamCity -Path '/app/rest/buildQueue' -Method POST -Body @{
      buildType = @{ id = $buildTypeId }
      properties = @{ property = @(@{ name = 'env.DEMO_FAIL_TEST'; value = $fail }) }
    }
    Write-Output "Queued validation build $($queued.id) with DEMO_FAIL_TEST=$fail."
  }
}
