param([Parameter(Mandatory)][string]$VMName,[int]$ExistingPid)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$log="$root\bin\hyperv-test.log"
try {
    $credential=Get-Credential -Message "ego-desktop: Enter the Windows account signed in to the test VM $VMName for PowerShell Direct."
    if (!$credential) {throw 'No credential provided'}
    $steps=@(
        if ($ExistingPid) {@{op='attach';pid=$ExistingPid;path='C:\Windows\System32\charmap.exe'}} else {@{op='launch';path='C:\Windows\System32\charmap.exe'}}
        @{op='wait';ms=2500},
        @{op='snapshot'},
        @{op='click';x=210;y=210},
        @{op='capture'},
        @{op='press';key='Menu+F4'}
    )
    $result=& "$root\backends\Invoke-Guest.ps1" -Backend HyperV -VMName $VMName -Credential $credential -Steps $steps
    if (!(Test-Path "$result\screen-1.png")) {throw 'No screenshot returned'}
    "PASS $result" | Set-Content $log -Encoding UTF8
} catch { "STOP $($_.Exception.Message) $($_.ScriptStackTrace)"|Set-Content $log -Encoding UTF8; exit 1 }
