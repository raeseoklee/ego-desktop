$ErrorActionPreference='Stop'
$steps=@(
    @{op='wait';ms=4500},
    @{op='launch';path='C:\Windows\System32\charmap.exe'},
    @{op='wait';ms=3500},
    @{op='click';x=210;y=120},
    @{op='snapshot'},
    @{op='capture'}
)
$results=& "$PSScriptRoot\..\backends\Invoke-Guest.ps1" -Backend Sandbox -Steps $steps
if (!(Test-Path "$results\screen-1.png")) {throw 'Guest screenshot missing'}
"PASS $results"
