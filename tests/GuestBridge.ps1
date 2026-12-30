# Exercise the exact remote exchange block without connecting to a VM.
$ErrorActionPreference='Stop'
$path=Join-Path $PSScriptRoot '..\src\Host\GuestBridge.ps1'
$tree=[Management.Automation.Language.Parser]::ParseFile($path,[ref]$null,[ref]$null)
$body=$tree.Find({param($node)
    $node -is [Management.Automation.Language.ScriptBlockAst] -and
    $node.ParamBlock -and $node.ParamBlock.Parameters.Count -eq 6
},$true).GetScriptBlock()
$base=Join-Path $env:TEMP ("ego-bridge-"+[guid]::NewGuid())
New-Item -ItemType Directory -Path "$base\in","$base\out" | Out-Null
$run=[guid]::NewGuid().ToString()
[IO.File]::WriteAllText("$base\out\status.json",'{"Frame":1}')
[IO.File]::WriteAllBytes("$base\out\frame.jpg",[byte[]](1,2,3))
$first=& $body $base 'first' 'request' $run 0 ''
if($first.Image -ne 'AQID' -or $first.Ready){throw 'Preview exchange'}
[IO.File]::WriteAllText("$base\out\$run.json",'result')
$next=& $body $base 'second' '' $run 1 $run
if($next.Image -or !$next.Ready -or [IO.File]::ReadAllText("$base\in\control.json") -ne 'second'){throw 'Result exchange'}
$null=& $body $base 'stop' '' '' 1 $run
if([IO.File]::Exists("$base\in\request.json") -or [IO.File]::Exists("$base\out\$run.json")){throw 'Cleanup'}
Write-Host 'PASS PowerShell Direct exchange block in local temporary directory'
