$ErrorActionPreference = 'Stop'

$envFile = Join-Path $PSScriptRoot '.env'
if (-not (Test-Path -LiteralPath $envFile)) {
    throw "Create $envFile with TEAMCITY_URL and TEAMCITY_TOKEN first."
}

foreach ($line in Get-Content -LiteralPath $envFile) {
    if ($line -match '^\s*(TEAMCITY_URL|TEAMCITY_TOKEN)\s*=\s*(.*?)\s*$') {
        $name = $Matches[1]
        $value = $Matches[2]
        if ($value.Length -ge 2 -and (($value.StartsWith('"') -and $value.EndsWith('"')) -or ($value.StartsWith("'") -and $value.EndsWith("'")))) {
            $value = $value.Substring(1, $value.Length - 2)
        }
        Set-Item -Path "Env:$name" -Value $value
    }
}

if ([string]::IsNullOrWhiteSpace($env:TEAMCITY_URL) -or [string]::IsNullOrWhiteSpace($env:TEAMCITY_TOKEN)) {
    throw '.env must define non-empty TEAMCITY_URL and TEAMCITY_TOKEN values.'
}

Push-Location (Join-Path $PSScriptRoot 'backstage')
try {
    yarn start
}
finally {
    Pop-Location
}
