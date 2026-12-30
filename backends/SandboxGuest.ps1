# Runs only inside a Windows Sandbox, from its read-only package mapping.
$ErrorActionPreference='Stop'
$out='C:\EgoResults'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or $PSScriptRoot -ne 'C:\EgoPackage') {throw 'Expected Windows Sandbox'}
try {
    $run=(Get-Content "$PSScriptRoot\run.txt" -Raw).Trim()
    $id=(Get-Process -Id $PID).SessionId
    if($id -le 0){throw 'No desktop'}
    $root="C:\EgoRun-$run"
    New-Item -ItemType Directory "$root\$run" -Force | Out-Null
    Copy-Item "$PSScriptRoot\Worker.exe","$PSScriptRoot\access.json" $root
    Copy-Item "$PSScriptRoot\steps.json" "$root\$run"
    $p=Start-Process "$root\Worker.exe" -ArgumentList "$id 0 $run" -WindowStyle Hidden -PassThru
    if (!$p.WaitForExit(60000)) {$p.Kill(); throw 'Worker timed out'}
    foreach ($pattern in 'events.log','summary.json','report.html','screen-*.png','frame-*.jpg') {
        Get-ChildItem "$root\$run" -Filter $pattern -File | Copy-Item -Destination $out
    }
    Copy-Item "$root\$run\done" $out
} catch {
    $_.Exception.Message | Set-Content "$out\bootstrap-error.txt"
    'failed' | Set-Content "$out\done"
}
