param([ValidateSet('All','Worker','Desktop','Mcp')][string]$Target='All')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $dotnet=if (Test-Path .dotnet\dotnet.exe) {"$PSScriptRoot\.dotnet\dotnet.exe"} else {'dotnet'}
    New-Item -ItemType Directory -Force bin | Out-Null
    $projects=switch ($Target) {
        'All' {'Host','Probe','Worker','Mcp'}
        'Desktop' {'Host','Probe','Worker'}
        default {$Target}
    }
    foreach ($project in $projects) {
        & $dotnet publish "src\$project" -c Release --no-self-contained -v:minimal
        if ($LASTEXITCODE) {throw "$project publish failed"}
    }
} finally {Pop-Location}
