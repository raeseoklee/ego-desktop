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
    if($Target -in 'Desktop','All'){
        $guest=New-Item -ItemType Directory -Force -Path "$PSScriptRoot\artifacts\guest-dev"
        & $dotnet publish src\Worker -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:AppHostRelativeDotNet= -p:AppHostDotNetSearch= -p:DebugType=None -p:PublishDir="$guest" -v:q
        if($LASTEXITCODE){throw 'Guest worker publish failed'}
        Copy-Item "$guest\Worker.exe" bin\GuestWorker.exe -Force
    }
    foreach ($project in $projects) {
        & $dotnet publish "src\$project" -c Release --no-self-contained -v:minimal
        if ($LASTEXITCODE) {throw "$project publish failed"}
    }
} finally {Pop-Location}
