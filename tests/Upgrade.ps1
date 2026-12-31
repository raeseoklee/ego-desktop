# Run from the repository root with trusted local builds of both installers.
[CmdletBinding()]
param([ValidatePattern('^\d+\.\d+\.\d+$')][string]$From='0.4.0')
$ErrorActionPreference='Stop'
$to=([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
if([version]$From -ge [version]($to.Split('-')[0]) -or [version]$From -lt [version]'0.4.0'){throw 'Unsupported upgrade pair'}
$dir=Join-Path $env:TEMP "EgoDesktop-upgrade-$([guid]::NewGuid())"
function Install-TestBuild([string]$Version,[string]$Language){
    $exe=Get-Item "artifacts/EgoDesktop-$Version-win-x64.exe"
    if((Get-Content "$exe.sha256" -Raw).Trim() -cne "$((Get-FileHash $exe).Hash)  $($exe.Name)" -or
        $exe.VersionInfo.ProductName.Trim() -cne 'Ego Desktop' -or $exe.VersionInfo.ProductVersion.Trim() -cne $Version){throw 'Unexpected setup file'}
    $argsList="/VERYSILENT /SUPPRESSMSGBOXES /SP- /NORESTART /PackageTest=1 /NOICONS /LANG=$Language /DIR=""$dir"""
    $process=Start-Process $exe.FullName -ArgumentList $argsList -WindowStyle Hidden -Wait -PassThru
    if($process.ExitCode -ne 0){throw "Setup failed $Version"}
    foreach($app in 'EgoDesktop','Worker','GuestWorker','EgoDesktop.Mcp'){
        if((Get-Item "$dir/$app.exe").VersionInfo.ProductVersion.Trim() -cne $Version){throw "Wrong version of $app"}
    }
}
Install-TestBuild $From ko
if((Get-Content "$dir/language.txt") -ne 'ko'){throw 'Wrong initial language'}
Set-Content "$dir/access.json" '{"Mode":"Observe","Images":"Off","Recording":false,"MaskPasswords":true,"KeepDays":7,"Apps":[]}' -NoNewline
Set-Content "$dir/resolution.txt" '1536x864' -NoNewline
New-Item "$dir/updates.off" -ItemType File | Out-Null
$files=Get-FileHash -LiteralPath @("$dir/access.json","$dir/language.txt","$dir/resolution.txt","$dir/updates.off")
Install-TestBuild $to en
foreach($file in $files){
    if((Get-FileHash -LiteralPath $file.Path).Hash -ne $file.Hash){throw "Upgrade changed $($file.Path)"}
}
Write-Host "PASS isolated setup $From -> $to preserved policy, locale, resolution and update preference"
