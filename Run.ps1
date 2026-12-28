param([switch]$Preview,[switch]$ConnectOnly,[switch]$Stop,[switch]$WaitForInput)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$parent=(Get-Process -Id $PID).SessionId
$exe="$PSScriptRoot\bin\EgoDesktop.exe"
$serviceId=Get-Content "$PSScriptRoot\bin\host.pid" -ErrorAction SilentlyContinue
$hostProcess=Get-Process EgoDesktop -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $parent -and $_.Path -eq $exe -and $_.Id -eq $serviceId }
if ($Stop) {
    foreach ($p in $hostProcess) {
        New-Item -Path "bin\stop-$($p.Id)" -ItemType File -Force | Out-Null
        if (!$p.WaitForExit(5000)) {throw 'Host busy. Close any pending Windows authentication dialog.'}
    }
    return
}
if (!(Test-Path $exe) -or !(Test-Path bin\Probe.exe)) {& .\build.ps1}
Add-Type -Namespace Ego -Name Connection -MemberDefinition @"
[System.Runtime.InteropServices.DllImport("wtsapi32.dll")]
public static extern bool WTSGetChildSessionId(out int id);
[System.Runtime.InteropServices.DllImport("wtsapi32.dll")]
static extern bool WTSQuerySessionInformationW(IntPtr server,int id,int cls,out IntPtr data,out int bytes);
[System.Runtime.InteropServices.DllImport("wtsapi32.dll")]
static extern void WTSFreeMemory(IntPtr data);
public static int State(int id){
    IntPtr p;int len;
    if(!WTSQuerySessionInformationW(IntPtr.Zero,id,8,out p,out len)) return -1;
    try{return System.Runtime.InteropServices.Marshal.ReadInt32(p);} finally{WTSFreeMemory(p);}
}
"@
$child=0
if (!$hostProcess) {
    if ([Ego.Connection]::WTSGetChildSessionId([ref]$child) -and $child -gt 0 -and [Ego.Connection]::State($child) -ne 4) {throw 'An existing child session belongs to another connection.'}
    $hostProcess=Start-Process $exe -ArgumentList "--background" -WindowStyle Hidden -PassThru
}
for ($i=0;$i -lt 120;$i++){
    if ($hostProcess.HasExited) {Get-Content bin\host.log -Tail 4; throw 'Connection ended'}
    if ([Ego.Connection]::WTSGetChildSessionId([ref]$child) -and $child -gt 0 -and $child -ne $parent -and [Ego.Connection]::State($child) -eq 0 -and (Get-Process explorer | Where-Object SessionId -eq $child)) {
        if ($Preview) {
            New-Item -Path "bin\preview-$($hostProcess.Id)" -ItemType File -Force | Out-Null
            return
        }
        if ($ConnectOnly) {return}
        Start-Sleep 3
        & .\Test-Child.ps1 -WaitForInput:$WaitForInput
        return
    }
    Start-Sleep 1
}
throw 'No child desktop after 120 seconds. Check Windows authentication and bin\host.log.'
