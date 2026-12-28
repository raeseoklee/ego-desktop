param([string]$Compiler)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
Push-Location $root
try {
    $dotnet=if(Test-Path .dotnet\dotnet.exe){"$root\.dotnet\dotnet.exe"}else{'dotnet'}
    if(!$Compiler){
        $Compiler=@("$root\artifacts\inno\tools\ISCC.exe","${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe","$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object {Test-Path $_} | Select-Object -First 1
    }
    if(!$Compiler){throw 'Install Inno Setup 6 or supply -Compiler with the path to ISCC.exe'}
    if(!(Test-Path bin\AxMSTSCLib.dll)){& .\build.ps1}
    $stage=New-Item -ItemType Directory -Path "$root\artifacts\stage-$([guid]::NewGuid())" -Force
    foreach($component in 'Worker','Host'){
        & $dotnet publish "src\$component" -c Release -r win-x64 --self-contained true -p:AppHostRelativeDotNet= -p:AppHostDotNetSearch= -p:DebugType=None -p:PublishDir="$stage" -v:q
        if($LASTEXITCODE){throw "$component publish failed"}
    }
    # Isolate the MCP SDK dependencies from the Windows Desktop runtime.
    $mcp=New-Item -ItemType Directory -Path "$root\artifacts\mcp-$([guid]::NewGuid())"
    & $dotnet publish src\Mcp -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:AppHostRelativeDotNet= -p:AppHostDotNetSearch= -p:DebugType=None -p:PublishDir="$mcp" -v:q
    if($LASTEXITCODE){throw "MCP publish failed"}
    Copy-Item "$mcp\EgoDesktop.Mcp.exe" $stage
    foreach($file in 'EgoDesktop.exe','EgoDesktop.Mcp.exe','Worker.exe','AxMSTSCLib.dll','MSTSCLib.dll','coreclr.dll'){
        if(!(Test-Path "$stage\$file")){throw "Missing $file"}
    }
    & $Compiler /Qp "/DStage=$stage" "$PSScriptRoot\EgoDesktop.iss"
    if($LASTEXITCODE){throw 'Setup compilation failed'}
    Get-FileHash artifacts\EgoDesktop-0.2.0-win-x64.exe
} finally {Pop-Location}
