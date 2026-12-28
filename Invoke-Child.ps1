param([Parameter(Mandatory)][object[]]$Steps)
$ErrorActionPreference='Stop'
$worker="$PSScriptRoot\bin\Worker.exe"
if (!(Test-Path $worker)) {& "$PSScriptRoot\build.ps1" -Target Worker}
& "$PSScriptRoot\Run.ps1" -ConnectOnly
$parent=(Get-Process -Id $PID).SessionId
$child=0
if (![Ego.Connection]::WTSGetChildSessionId([ref]$child) -or $child -le 0 -or $parent -eq $child) {throw 'Missing child session'}
$run=[guid]::NewGuid().ToString()
$dir="$PSScriptRoot\bin\$run"
New-Item -ItemType Directory -Path $dir | Out-Null
$taskName="EgoWorker-$run"
$scheduler=New-Object -ComObject Schedule.Service
$scheduler.Connect()
$folder=$scheduler.GetFolder('\')
$definition=$scheduler.NewTask(0)
$definition.Principal.UserId=[Security.Principal.WindowsIdentity]::GetCurrent().Name
$definition.Principal.LogonType=3
$definition.Settings.ExecutionTimeLimit='PT1M'
$definition.Settings.DisallowStartIfOnBatteries=$false
$action=$definition.Actions.Create(0)
$action.Path=$worker
$action.Arguments="$child $parent $run"
$task=$folder.RegisterTaskDefinition($taskName,$definition,2,$definition.Principal.UserId,$null,3)
try {
    ConvertTo-Json -InputObject $Steps -Depth 5 | Set-Content "$dir\steps.json" -Encoding UTF8
    $instance=$task.RunEx($null,4,$child,$null)
    $deadline=[DateTime]::UtcNow.AddSeconds(50)
    while (!(Test-Path "$dir\done")) {
        if ([DateTime]::UtcNow -gt $deadline) {$instance.Stop(); throw "Worker timeout. See $dir"}
        Start-Sleep -Milliseconds 100
    }
    Get-Content "$dir\events.log" -Encoding UTF8
    if ((Get-Content "$dir\done") -ne 'ok') {throw "Worker stopped. See $dir"}
} finally {
    $folder.DeleteTask($taskName,0)
    Remove-Item -LiteralPath "$dir\steps.json" -ErrorAction SilentlyContinue
}
