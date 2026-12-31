# Opt-in UI integration. Requires a connected, idle Windows child session.
# Never starts a session or sends any input to the parent.
param([switch]$BuildOnly,[switch]$NoBuild,[switch]$IncludePointer,[switch]$IncludeWindowCapture,[switch]$ReadOnly,[switch]$McpReplay)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$dotnet=if(Test-Path "$root\.dotnet\dotnet.exe"){"$root\.dotnet\dotnet.exe"}else{'dotnet'}
$stage="$root\artifacts\fixture-stage"
if(!$NoBuild){
    foreach($proj in 'tests\Fixture','src\Worker'){
        & $dotnet publish "$root\$proj" -c Release -r win-x64 --self-contained true -m:1 -p:UseSharedCompilation=false -p:AppHostRelativeDotNet= -p:AppHostDotNetSearch= -p:PublishDir="$stage" -v:q
        if($LASTEXITCODE){throw "$proj build failed"}
    }
}
if($BuildOnly){return}
if(!('EgoFixtureSession' -as [type])){
    Add-Type -TypeDefinition @'
using System.Runtime.InteropServices;
public static class EgoFixtureSession {
    [DllImport("wtsapi32.dll")] public static extern bool WTSGetChildSessionId(out int id);
}
'@
}
$parent=(Get-Process -Id $PID).SessionId
$child=0
if(![EgoFixtureSession]::WTSGetChildSessionId([ref]$child) -or $child -le 0 -or $child -eq $parent){throw 'No separate child session'}
if($McpReplay){
    if($ReadOnly -or !$env:EGO_TEST_BIN){throw 'Replay requires an isolated test host and permits input'}
    $folder=Get-Item -LiteralPath $env:EGO_TEST_BIN
    if($folder.Parent.FullName -ne "$root\artifacts" -or $folder.Name -notmatch '^focus-[a-f0-9-]{36}$' -or
        $folder.LinkType -or (Test-Path "$folder\fixture.ready")){throw 'Use a fresh artifacts/focus-GUID host'}
}else{
    $folder=New-Item -ItemType Directory -Path "$root\artifacts\fixture-$([guid]::NewGuid())"
    Copy-Item -Path "$stage\*" -Destination $folder -Recurse
}
$exe="$folder\EgoFixture.exe"
$policy=@{Mode='Restricted';Apps=@($exe);Images='Window';Recording=$false;MaskPasswords=$true;KeepDays=0}
function Save-FixturePolicy {
    $policy|ConvertTo-Json|Set-Content "$folder\access.json" -Encoding utf8
    & "$PSScriptRoot\FixtureApproval.ps1" -Folder $folder.FullName
}
if(!$McpReplay){Save-FixturePolicy}
function Assert-FixtureIdle {
    $now=0
    if(![EgoFixtureSession]::WTSGetChildSessionId([ref]$now) -or $child -ne $now){throw 'Session changed'}
    if(Get-Process -Name Worker -ErrorAction SilentlyContinue|Where-Object SessionId -eq $child){throw 'Worker already active'}
    foreach($dir in "$root\bin","$env:LOCALAPPDATA\Programs\Ego Desktop","$folder"){
        if((Test-Path "$dir\session-$child.pause") -or (Test-Path "$dir\session-$child.active")){throw 'Child desktop busy'}
    }
}
$scheduler=New-Object -ComObject Schedule.Service
$scheduler.Connect()
$tasks=$scheduler.GetFolder('\')
$identity=[Security.Principal.WindowsIdentity]::GetCurrent().Name
function Start-FixtureTask([string]$file,[string]$arguments,[string]$signal,[string]$interrupt){
    Assert-FixtureIdle
    $taskName="EgoTest-$([guid]::NewGuid())"
    $definition=$scheduler.NewTask(0)
    $definition.Principal.UserId=$identity
    $definition.Principal.LogonType=3
    $definition.Settings.ExecutionTimeLimit='PT2M'
    $definition.Settings.DisallowStartIfOnBatteries=$false
    $action=$definition.Actions.Create(0)
    $action.Path=$file
    $action.Arguments=$arguments
    $task=$tasks.RegisterTaskDefinition($taskName,$definition,2,$identity,$null,3)
    try{
        $instance=$task.RunEx($null,4,$child,$null)
        $limit=[DateTime]::UtcNow.AddSeconds(20)
        while(!(Test-Path -LiteralPath $signal)){
            if($interrupt -and (Test-Path "$folder\session-$child.active")){
                switch($interrupt){
                    'pause' {New-Item "$folder\session-$child.pause" -ItemType File | Out-Null}
                    'cancel' {New-Item (Join-Path (Split-Path $signal) 'cancel') -ItemType File | Out-Null}
                    'policy' {Save-FixturePolicy}
                }
                $interrupt=''
            }
            if([DateTime]::UtcNow -gt $limit){$instance.Stop();throw "Timeout waiting for $signal"}
            Start-Sleep -Milliseconds 100
        }
    }finally{$tasks.DeleteTask($taskName,0)}
}
function Invoke-FixtureBatch([array]$actions,[string]$expected='ok',[string]$interrupt){
    $run=[guid]::NewGuid().ToString()
    $dir=New-Item -ItemType Directory -Path "$folder\$run"
    $expectedError=$actions[-1].expected
    $actions[-1].Remove('expected')
    $steps=@(@{op='attach';pid=$target;path=$exe})+$actions
    ConvertTo-Json -InputObject $steps -Depth 6 |Set-Content "$dir\steps.json" -Encoding utf8
    Start-FixtureTask "$folder\Worker.exe" "$child $parent $run" "$dir\done" $interrupt
    if($interrupt -eq 'pause'){Remove-Item -LiteralPath "$folder\session-$child.pause"}
    if(Test-Path "$folder\session-$child.active"){throw 'Worker did not release activity marker'}
    $summary=Get-Content "$dir\summary.json" -Raw | ConvertFrom-Json
    if($interrupt -and ($summary.outcome -ne 'STOP' -or 'snapshot' -in $summary.operations)){
        throw "Unexpected continuation after $interrupt"
    }
    $log=Get-Content "$dir\events.log" -Raw
    if($log -match 'SecretField|SYNTHETIC'){throw 'Password information in snapshot'}
    if((Get-Content "$dir\done") -ne $expected -or ($expected -eq 'failed' -and !$log.Contains($expectedError))){
        throw "Unexpected fixture result. $log"
    }
    if($expected -eq 'ok' -and $actions[-1].op -eq 'capture_window'){
        Add-Type -AssemblyName System.Drawing
        $image=[Drawing.Bitmap]::new("$dir\screen-1.png")
        try{
            if($image.GetPixel($maskX,$maskY).ToArgb() -ne [Drawing.Color]::Black.ToArgb()){throw 'Password field not masked'}
            if($image.GetPixel($maskX,($maskY+180)).ToArgb() -eq [Drawing.Color]::Black.ToArgb()){throw 'Unexpected black capture'}
        }finally{$image.Dispose()}
    }
    Write-Host "PASS $($actions[-1].op) ($expected)"
    Start-Sleep -Milliseconds 250
}
try{
    Start-FixtureTask $exe "$child $parent" "$folder\fixture.ready"
    if($McpReplay){
        node "$root\tests\mcp.mjs" --fixture
        if($LASTEXITCODE){throw 'MCP fixture replay failed'}
        return
    }
    $target,$x,$y,$maskX,$maskY=(Get-Content "$folder\fixture.ready").Split(',')|ForEach-Object {[int]$_}
    $editor=@{automationId='editor';controlType='Edit'}
    Invoke-FixtureBatch @(
        @{op='snapshot'},
        @{op='find';selector=$editor},
        @{op='wait_for';selector=$editor;state='enabled';ms=500},
        @{op='assert_element';selector=@{automationId='password'};state='absent'}
    )
    Invoke-FixtureBatch @(@{op='find';selector=@{name='Submit'};expected='Ambiguous selector'}) 'failed'
    Invoke-FixtureBatch @(@{op='capture';expected='capture_window'}) 'failed'
    Invoke-FixtureBatch @(@{op='wait_for';selector=@{name='Missing'};ms=200;expected='timed out'}) 'failed'
    foreach($case in @(
        @{trigger='cancel';message='Cancelled'},
        @{trigger='pause';message='Control requested by user'},
        @{trigger='policy';message='Access settings changed'}
    )){
        Invoke-FixtureBatch @(@{op='wait';ms=3000},@{op='snapshot';expected=$case.message}) 'failed' $case.trigger
        Write-Host "PASS interrupt $($case.trigger)"
    }
    if(!$ReadOnly){
      Invoke-FixtureBatch @(
        @{op='focus'},
        @{op='set_value';selector=$editor;text='example'},
        @{op='assert_element';selector=$editor;state='value';text='example'},
        @{op='invoke';selector=@{automationId='submit'}},
        @{op='wait_for';selector=@{automationId='result';name='Passed'};ms=3000},
        @{op='click';selector=$editor},
        @{op='press';key='ControlKey+A'},
        @{op='type';text='keyboard'},
        @{op='assert_element';selector=$editor;state='value';text='keyboard'},
        @{op='assert_element';selector=@{automationId='password'};state='absent'}
      )
    }
    if(!$ReadOnly -and $IncludeWindowCapture){Invoke-FixtureBatch @(@{op='capture_window'})}
    if(!$ReadOnly -and $IncludePointer){
        Invoke-FixtureBatch @(
            @{op='click';selector=@{automationId='submit'}},
            @{op='move';x=$x;y=$y},@{op='right_click';x=$x;y=$y},
            @{op='double_click';x=$x;y=$y},@{op='scroll';x=$x;y=$y;delta=-1},
            @{op='drag';x=$x;y=$y;toX=($x+160);toY=($y+60);ms=450}
        )
        $seen=Get-Content "$folder\fixture.txt"
        if($seen[-1] -ne 'up Left' -or $seen[-2] -ne 'drag'){throw 'Drag did not end with a release'}
        foreach($event in 'down Right','up Right','double','wheel -120','drag','up Left'){
            if($event -notin $seen){throw "Missing fixture event $event"}
        }
        Invoke-FixtureBatch @(@{op='click';x=0;y=0;expected='Pointer blocked'}) 'failed'
    }
    $policy.Mode='Observe'
    Save-FixturePolicy
    Invoke-FixtureBatch @(@{op='focus';expected='Observe mode blocks'}) 'failed'
    Invoke-FixtureBatch @(@{op='invoke';selector=@{automationId='submit'};expected='Observe mode blocks'}) 'failed'
    $policy.Apps=@()
    Save-FixturePolicy
    Invoke-FixtureBatch @(@{op='snapshot';expected='App not approved'}) 'failed'
}finally{
    New-Item "$folder\fixture.close" -ItemType File -Force|Out-Null
    & "$PSScriptRoot\FixtureApproval.ps1" -Folder $folder.FullName -File cleanup
    Write-Host "Test folder $folder"
}
