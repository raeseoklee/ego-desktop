# Run from the repository root with PowerShell 7.
$ErrorActionPreference='Stop'
$version=([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
$exe=Get-Item "artifacts/EgoDesktop-$version-win-x64.exe"
function Test-EgoProductMetadata([System.IO.FileInfo]$File) {
    $info=$File.VersionInfo
    if($info.ProductName.Trim() -cne 'Ego Desktop' -or $info.ProductVersion.Trim() -cne $version){
        throw "Unexpected product metadata in $($File.Name): $($info.ProductName) $($info.ProductVersion)"
    }
    Write-Host "PASS $($File.Name) product metadata ($version)"
}
Test-EgoProductMetadata $exe
powershell.exe -NoProfile -File "$PSScriptRoot/GuestBridge.ps1"
if($LASTEXITCODE){throw 'PowerShell 5.1 file exchange failed'}
if((Get-Content "$exe.sha256") -ne "$((Get-FileHash $exe).Hash)  $($exe.Name)"){throw 'Bad installer checksum'}
$en=Get-Content src/Host/en.json -Raw | ConvertFrom-Json -AsHashtable
$ko=Get-Content src/Host/ko.json -Raw | ConvertFrom-Json -AsHashtable
if(Compare-Object @($en.Keys) @($ko.Keys) -CaseSensitive){throw 'Translation keys differ'}
foreach($key in $en.Keys){
    if(!$en[$key] -or !$ko[$key]){throw "Empty message $key"}
    $placeholders=foreach($text in $en[$key],$ko[$key]){
        ([regex]::Matches($text,'\{\d+\}').Value | Sort-Object) -join ','
    }
    if($placeholders[0] -ne $placeholders[1]){throw "Bad placeholders in $key"}
}
$oldBin=$env:EGO_TEST_BIN
try {
    foreach($language in 'en','ko'){
        $dir=Join-Path $env:TEMP "EgoDesktop-package-$([guid]::NewGuid())"
        $argsList="/VERYSILENT /SUPPRESSMSGBOXES /SP- /NORESTART /PackageTest=1 /NOICONS /DIR=`"$dir`""
        if($language -eq 'ko'){$argsList+=' /LANG=ko'}
        $result=Start-Process $exe.FullName -ArgumentList $argsList -WindowStyle Hidden -Wait -PassThru
        if($result.ExitCode -ne 0){throw "Setup failed: $($result.ExitCode)"}
        if((Get-Content "$dir/language.txt") -ne $language){throw "Unexpected language for $language"}
        foreach($file in 'EgoDesktop.exe','Worker.exe','GuestWorker.exe','GuestBridge.ps1','EgoDesktop.Mcp.exe','LICENSE','THIRD-PARTY-NOTICES.md','licenses/Packages.txt','licenses/MCP-LICENSE','licenses/Runtime-MIT.txt','PRIVACY.md','PRIVACY.ko.md'){
            if(!(Test-Path "$dir/$file" -PathType Leaf)){throw "Missing $file"}
        }
        foreach($name in 'EgoDesktop.exe','EgoDesktop.Mcp.exe','Worker.exe','GuestWorker.exe'){
            Test-EgoProductMetadata (Get-Item "$dir/$name")
        }
        $env:EGO_TEST_BIN=$dir
        node tests/mcp.mjs --offline
        if($LASTEXITCODE){throw "MCP failed for $language"}
        Write-Host "PASS $language setup and MCP discovery"
        if($language -eq 'en' -and (Get-Process -Id $PID).SessionId -gt 0){
            node tests/GuestLoop.mjs
            if($LASTEXITCODE){throw 'Guest worker loop failed'}
            node tests/mcp.mjs --guest-loop
            if($LASTEXITCODE){throw 'MCP guest loop failed'}
        }
        if($language -eq 'ko'){
            $policy='{"Mode":"Observe","Images":"Off","Recording":false,"MaskPasswords":true,"KeepDays":7,"Apps":[]}'
            Set-Content -LiteralPath "$dir/access.json" -Value $policy -NoNewline
            New-Item "$dir/updates.off" -ItemType File | Out-Null
            $again=Start-Process $exe.FullName -ArgumentList ($argsList.Replace('/LANG=ko','/LANG=en')) -WindowStyle Hidden -Wait -PassThru
            if($again.ExitCode -ne 0 -or (Get-Content "$dir/access.json" -Raw) -cne $policy -or
                (Get-Content "$dir/language.txt") -ne 'ko' -or !(Test-Path "$dir/updates.off")){
                throw 'Setup did not preserve update, access or language settings'
            }
            Write-Host 'PASS in-place setup preserves update, access and language settings'
        }
    }
} finally { $env:EGO_TEST_BIN=$oldBin }
