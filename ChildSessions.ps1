param([switch]$Disable)
$ErrorActionPreference='Stop'
Add-Type -Namespace Ego -Name Settings -MemberDefinition @"
[System.Runtime.InteropServices.DllImport("wtsapi32.dll", SetLastError=true)]
public static extern bool WTSEnableChildSessions(bool enabled);
[System.Runtime.InteropServices.DllImport("wtsapi32.dll", SetLastError=true)]
public static extern bool WTSIsChildSessionsEnabled(out bool enabled);
"@
$enabled=$false
if (![Ego.Settings]::WTSIsChildSessionsEnabled([ref]$enabled)) {throw 'Query failed'}
if ($enabled -eq !$Disable) {Write-Output "Child sessions enabled = $enabled"; exit 0}
if (!([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $arguments='-NoProfile -ExecutionPolicy Bypass -File "' + $PSCommandPath + '"'
    if ($Disable) {$arguments+=' -Disable'}
    $process=Start-Process powershell.exe -Verb RunAs -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode) {throw 'Admin operation failed'}
} elseif (![Ego.Settings]::WTSEnableChildSessions(!$Disable)) {throw 'WTSEnableChildSessions failed'}
if (![Ego.Settings]::WTSIsChildSessionsEnabled([ref]$enabled) -or $enabled -ne !$Disable) {throw 'Setting did not change'}
Write-Output "Child sessions enabled = $enabled"
