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
    # Keep the PE ProductVersion identical across the installer and our executables.
    # The release attestation identifies the source commit.
    $restore=@('-p:IncludeSourceRevisionInInformationalVersion=false',
        '-p:RestoreSources=https://api.nuget.org/v3/index.json','-p:NuGetAuditMode=all',
        '-p:WarningsAsErrors=NU1900%3BNU1903%3BNU1904%3BNU1905')
    $stage=New-Item -ItemType Directory -Path "$root\artifacts\stage-$([guid]::NewGuid())" -Force
    $guest=New-Item -ItemType Directory -Path "$root\artifacts\guest-$([guid]::NewGuid())"
    & $dotnet publish src\Worker @restore -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:AppHostRelativeDotNet= -p:AppHostDotNetSearch= -p:DebugType=None -p:PublishDir="$guest" -v:q
    if($LASTEXITCODE){throw 'Guest worker publish failed'}
    Copy-Item "$guest\Worker.exe" "$stage\GuestWorker.exe"
    foreach($component in 'Worker','Host'){
        & $dotnet publish "src\$component" @restore -c Release -r win-x64 --self-contained true -p:AppHostRelativeDotNet= -p:AppHostDotNetSearch= -p:DebugType=None -p:PublishDir="$stage" -v:q
        if($LASTEXITCODE){throw "$component publish failed"}
    }
    # Isolate the MCP SDK dependencies from the Windows Desktop runtime.
    $mcp=New-Item -ItemType Directory -Path "$root\artifacts\mcp-$([guid]::NewGuid())"
    & $dotnet publish src\Mcp @restore -p:NuGetLockFilePath="$PSScriptRoot\mcp.lock.json" -p:RestoreLockedMode=true -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:AppHostRelativeDotNet= -p:AppHostDotNetSearch= -p:DebugType=None -p:PublishDir="$mcp" -v:q
    if($LASTEXITCODE){throw "MCP publish failed"}
    Copy-Item "$mcp\EgoDesktop.Mcp.exe" $stage
    foreach($file in 'EgoDesktop.exe','EgoDesktop.Mcp.exe','Worker.exe','GuestWorker.exe','GuestBridge.ps1','coreclr.dll'){
        if(!(Test-Path "$stage\$file")){throw "Missing $file"}
    }
    & "$PSScriptRoot\Notices.ps1" -Stage $stage -McpManifest "$root\src\Mcp\bin\Release\net10.0-windows\win-x64\EgoDesktop.Mcp.deps.json"
    $excluded=Get-ChildItem $stage -File -Recurse | Where-Object Name -in 'mstscax.dll','AxImp.exe','AxMSTSCLib.dll','MSTSCLib.dll'
    if($excluded){throw "Unexpected RDP binaries in setup: $excluded"}
    $version=([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
    if($version -cnotmatch '^[0-9]+\.[0-9]+\.[0-9]+(-beta\.[1-9][0-9]*)?$'){throw "Invalid release version: $version"}
    & $Compiler /Qp "/DStage=$stage" "/DReleaseVersion=$version" "/DNumericVersion=$($version.Split('-')[0])" "$PSScriptRoot\EgoDesktop.iss"
    if($LASTEXITCODE){throw 'Setup compilation failed'}
    $name="EgoDesktop-$version-win-x64.exe"
    $hash=Get-FileHash "artifacts\$name" -Algorithm SHA256
    "$($hash.Hash)  $name" | Set-Content "artifacts\$name.sha256" -Encoding ascii
    $hash
} finally {Pop-Location}
