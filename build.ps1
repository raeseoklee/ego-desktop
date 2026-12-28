param([ValidateSet('All','Worker','Desktop','Mcp')][string]$Target='All')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $dotnet=if (Test-Path .dotnet\dotnet.exe) {"$PSScriptRoot\.dotnet\dotnet.exe"} else {'dotnet'}
    New-Item -ItemType Directory -Force bin | Out-Null
    if ($Target -in 'All','Desktop' -and !(Test-Path bin\AxMSTSCLib.dll)) {
        Push-Location bin
        try {
            & "${env:ProgramFiles(x86)}\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\x64\AxImp.exe" "$env:windir\system32\mstscax.dll"
            if ($LASTEXITCODE) {throw 'AxImp failed'}
        } finally {Pop-Location}
    }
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
