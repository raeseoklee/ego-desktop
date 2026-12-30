[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Sandbox','HyperV')][string]$Backend,
    [Parameter(Mandatory)][object[]]$Steps,
    [string]$VMName,
    [pscredential]$Credential,
    [switch]$PrepareOnly,
    [switch]$Rebuild
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$worker="$root\bin\guest\Worker.exe"
if ($Rebuild -or !(Test-Path $worker) -or (Get-ChildItem "$root\src\Worker\*.cs","$root\src\Shared\*.cs","$root\Lease.cs" | Where-Object LastWriteTimeUtc -gt (Get-Item $worker).LastWriteTimeUtc)) {
    $dotnet=if (Test-Path "$root\.dotnet\dotnet.exe") {"$root\.dotnet\dotnet.exe"} else {'dotnet'}
    & $dotnet publish "$root\src\Worker" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:AppHostRelativeDotNet= -p:AppHostDotNetSearch= -p:PublishDir="$root\bin\guest" -v:q
    if ($LASTEXITCODE) {throw 'Guest build failed'}
}
$run=[guid]::NewGuid().ToString()
$dir="$root\bin\guests\$run"
$package="$dir\package"
$results="$dir\results"
New-Item -ItemType Directory -Path $package,$results -Force | Out-Null
Copy-Item $worker $package
# Preserve standalone, user-supplied batch semantics in the private guest directory only.
@{Mode='Full';Images='Desktop';KeepDays=0;Recording=$true;MaskPasswords=$false;Apps=@()} |
    ConvertTo-Json | Set-Content "$package\access.json" -Encoding UTF8
ConvertTo-Json -InputObject $Steps -Depth 6 | Set-Content "$package\steps.json" -Encoding UTF8
$run | Set-Content "$package\run.txt" -Encoding Ascii
if ($Backend -eq 'Sandbox') {
    Copy-Item "$PSScriptRoot\SandboxGuest.ps1" $package
    $src=[Security.SecurityElement]::Escape($package)
    $dst=[Security.SecurityElement]::Escape($results)
    @"
<Configuration>
  <Networking>Disable</Networking>
  <ClipboardRedirection>Disable</ClipboardRedirection>
  <MappedFolders>
    <MappedFolder><HostFolder>$src</HostFolder><SandboxFolder>C:\EgoPackage</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>
    <MappedFolder><HostFolder>$dst</HostFolder><SandboxFolder>C:\EgoResults</SandboxFolder><ReadOnly>false</ReadOnly></MappedFolder>
  </MappedFolders>
  <LogonCommand><Command>powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File C:\EgoPackage\SandboxGuest.ps1</Command></LogonCommand>
</Configuration>
"@ | Set-Content "$dir\desktop.wsb" -Encoding UTF8
    if ($PrepareOnly) {return "$dir\desktop.wsb"}
    if (Get-Process WindowsSandbox,WindowsSandboxClient -ErrorAction SilentlyContinue) {throw 'A Sandbox is already running'}
    & "$root\Invoke-Child.ps1" @(@{op="start";path="$env:windir\System32\WindowsSandbox.exe";args='"'+$dir+'\desktop.wsb"'}) | Out-Host
    $deadline=[DateTime]::UtcNow.AddSeconds(150)
    while (!(Test-Path "$results\done")) {
        if ([DateTime]::UtcNow -gt $deadline) {throw "Sandbox timeout. Inspect $dir"}
        Start-Sleep -Milliseconds 500
    }
} else {
    if ($PrepareOnly) {return $package}
    if (!$VMName -or !$Credential) {throw 'Supply an existing isolated VMName and PSCredential'}
    & "$PSScriptRoot\HyperV.ps1" -VMName $VMName -Credential $Credential -Package $package -Results $results -Run $run
}
Write-Output $results
if ((Get-Content "$results\done" -Raw).Trim() -ne 'ok') {throw "Guest failed. Review $results"}
