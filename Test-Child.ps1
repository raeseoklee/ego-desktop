param([switch]$WaitForInput)
$ErrorActionPreference='Stop'
Add-Type -Namespace Ego -Name Session -MemberDefinition @"
[System.Runtime.InteropServices.DllImport("wtsapi32.dll")]
public static extern bool WTSGetChildSessionId(out int id);
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern IntPtr GetForegroundWindow();
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool GetLastInputInfo([System.Runtime.InteropServices.In,System.Runtime.InteropServices.Out] uint[] info);
"@
$parent=(Get-Process -Id $PID).SessionId
$child=0
if (![Ego.Session]::WTSGetChildSessionId([ref]$child) -or $child -le 0 -or $parent -eq $child) {throw 'No separate child session. No input sent.'}
if (!(Get-Process explorer | Where-Object SessionId -eq $child)) {throw 'Child desktop not ready'}
if ($WaitForInput) {
    $sample=[uint32[]]@(8,0)
    if (![Ego.Session]::GetLastInputInfo($sample)) {throw "Input monitoring unavailable"}
    $initial=$sample[1]
    $deadline=[DateTime]::UtcNow.AddMinutes(2)
    Write-Output "Waiting for console input..."
    do {
        Start-Sleep -Milliseconds 100
        if ([DateTime]::UtcNow -ge $deadline) {throw "No console input detected"}
        if (![Ego.Session]::GetLastInputInfo($sample)) {throw "Input monitoring unavailable"}
    } while ($sample[1] -eq $initial)
    $current=0
    if (![Ego.Session]::WTSGetChildSessionId([ref]$current) -or $current -ne $child) {throw "Child session changed"}
}
$run=[guid]::NewGuid().ToString()
$log="$PSScriptRoot\bin\$run.log"
$taskName="EgoProbe-$run"
$scheduler=New-Object -ComObject Schedule.Service
$scheduler.Connect()
$folder=$scheduler.GetFolder('\')
$definition=$scheduler.NewTask(0)
$definition.Principal.UserId=[Security.Principal.WindowsIdentity]::GetCurrent().Name
$definition.Principal.LogonType=3
$definition.Settings.ExecutionTimeLimit='PT1M'
$definition.Settings.DisallowStartIfOnBatteries=$false
$action=$definition.Actions.Create(0)
$action.Path="$PSScriptRoot\bin\Probe.exe"
$action.Arguments="$child $parent $run"
$task=$folder.RegisterTaskDefinition($taskName,$definition,2,$definition.Principal.UserId,$null,3)
try {
    $null=$task.RunEx($null,4,$child,$null)
    $info=[uint32[]]@(8,0)
    $last=0
    $changes=0
    $focusChanges=0
    $focus=[Ego.Session]::GetForegroundWindow()
    for ($i=0;$i -lt 350;$i++){
        Start-Sleep -Milliseconds 100
        if ((Test-Path $log)) {
            if ([Ego.Session]::GetLastInputInfo($info) -and $last -ne $info[1]) {
                if ($last) {$changes++}
                $last=$info[1]
            }
            $now=[Ego.Session]::GetForegroundWindow()
            if ($focus -ne $now) {$focusChanges++;$focus=$now}
            if ((Get-Content $log -Tail 1) -match 'PASS|FAIL|STOP') {break}
        }
    }
    "parent=$parent child=$child parent input changes=$changes foreground changes=$focusChanges" | Tee-Object -FilePath "$log.summary"
    Get-Content $log
    if ((Get-Content $log -Tail 1) -notmatch 'PASS') {throw 'Probe failed'}
} finally {$folder.DeleteTask($taskName,0)}
