# Test the sampler with synthetic process counters. No desktop or VM is launched.
$ErrorActionPreference='Stop'
$bin=New-Item -ItemType Directory -Force -Path "$PSScriptRoot\..\artifacts\monitor-fixture-$([guid]::NewGuid())"
$exe=Join-Path $bin.FullName 'EgoDesktop.exe'
New-Item -ItemType File -Path $exe | Out-Null
Set-Content "$bin\host.pid" '123'
function Get-Process {
    [CmdletBinding()]param([string[]]$Name)
    $script:tick++
    foreach($id in 123,456){
        if($case -eq 'exit' -and $id -eq 123 -and $script:tick -gt 1){continue}
        $start=[datetime]'2026-01-01'
        if($case -eq 'reuse' -and $id -eq 123 -and $script:tick -gt 1){$start=$start.AddSeconds(1)}
        $p=[pscustomobject]@{
            Path=$exe;ProcessName='EgoDesktop';Id=$id;StartTime=$start
            TotalProcessorTime=[TimeSpan]::FromSeconds(0.05*$script:tick)
            PrivateMemorySize64=(10+$script:tick)*1MB
        }
        $p | Add-Member -MemberType ScriptMethod -Name Dispose -Value {} -PassThru
    }
}
function Start-Sleep {
    param([int]$Milliseconds)
    if($case -eq 'gap'){$Milliseconds+=1200}
    Microsoft.PowerShell.Utility\Start-Sleep -Milliseconds $Milliseconds
}
foreach($case in 'normal','exit','reuse','gap'){
    $script:tick=0
    $failed=$null
    try{$dir=& "$PSScriptRoot\Monitor.ps1" -Bin $bin.FullName -SmokeSeconds 1 -Interval 1}
    catch{$failed=$_.Exception.Message}
    if($case -eq 'normal'){
        if($failed){throw $failed}
        $summary=Get-Content "$dir\summary.json" -Raw | ConvertFrom-Json
        $samples=@(Import-Csv "$dir\samples.csv")
        if($summary.state -ne 'Smoke' -or $summary.samples -ne 2 -or $samples.Count -ne 2 -or
           $summary.watchedGrowthMiB -ne 1 -or $summary.privateGrowthMiB -ne 2 -or
           $summary.averageCpu -le 0 -or !$samples[-1].power -or $summary.hours*3600 -lt 1){
            throw 'Missing baseline, final sample or growth data'
        }
    }elseif($case -eq 'gap'){
        if($failed -notlike 'Sampling gaps detected*'){throw "Missed sample gap $failed"}
    }elseif($failed -notlike 'The watched host stopped*'){throw "Missed host change $failed"}
    Write-Host "PASS monitor $case"
}
