param(
  [Parameter(Mandatory = $true)]
  [string] $Token,
  [string] $ServerUrl = 'http://localhost:8111'
)

$ErrorActionPreference = 'Stop'
$ServerUrl = $ServerUrl.TrimEnd('/')
$headers = @{
  Authorization = "Bearer $Token"
  Accept = 'application/json'
}

function Invoke-TeamCityApi {
  param(
    [string] $Path,
    [ValidateSet('GET', 'POST')]
    [string] $Method = 'GET',
    [object] $Body
  )

  $parameters = @{
    Uri = "$ServerUrl$Path"
    Method = $Method
    Headers = $headers
  }
  if ($null -ne $Body) {
    $parameters.ContentType = 'application/json'
    $parameters.Body = $Body | ConvertTo-Json -Depth 10 -Compress
  }
  Invoke-RestMethod @parameters
}

try {
  $null = Invoke-TeamCityApi -Path '/app/rest/projects/id:E2E_POC'
  Write-Output 'TeamCity project E2E_POC already exists.'
} catch {
  if ($_.Exception.Response.StatusCode.value__ -ne 404) { throw }
  $null = Invoke-TeamCityApi -Method POST -Path '/app/rest/projects' -Body @{
    id = 'E2E_POC'
    name = 'E2E POC'
    parentProject = @{ locator = 'id:_Root' }
  }
  Write-Output 'Created TeamCity project E2E_POC.'
}

$buildTypeId = 'E2E_POC_E2E_Sample'
try {
  $buildType = Invoke-TeamCityApi -Path "/app/rest/buildTypes/id:$buildTypeId"
  Write-Output "TeamCity build configuration $buildTypeId already exists."
} catch {
  if ($_.Exception.Response.StatusCode.value__ -ne 404) { throw }
  $buildType = Invoke-TeamCityApi -Method POST -Path '/app/rest/projects/id:E2E_POC/buildTypes' -Body @{
    id = $buildTypeId
    name = 'E2E Sample'
  }
  Write-Output "Created TeamCity build configuration $($buildType.id)."
}

$steps = Invoke-TeamCityApi -Path "/app/rest/buildTypes/id:$buildTypeId/steps"
if (-not $steps.step -or $steps.step.Count -eq 0) {
  $null = Invoke-TeamCityApi -Method POST -Path "/app/rest/buildTypes/id:$buildTypeId/steps" -Body @{
    name = 'Run .NET HTTP E2E tests'
    type = 'simpleRunner'
    properties = @{
      property = @(
        @{ name = 'script.content'; value = 'bash /workspace/e2e-sample/run-in-teamcity.sh' },
        @{ name = 'teamcity.step.mode'; value = 'default' },
        @{ name = 'use.custom.script'; value = 'true' }
      )
    }
  }
  Write-Output 'Added the .NET test command step.'
}

$build = Invoke-TeamCityApi -Method POST -Path '/app/rest/buildQueue' -Body @{
  buildType = @{ id = $buildTypeId }
}
Write-Output "Queued build $($build.id) ($($build.buildType.id))."
Write-Output "Open $ServerUrl/buildConfiguration/$buildTypeId to follow it."
