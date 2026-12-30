# Passive measurements for a dedicated test installation. Never starts or stops a desktop.
[CmdletBinding(DefaultParameterSetName='Run')]
param(
    [Parameter(Mandatory)][string]$Bin,
    [Parameter(ParameterSetName='Run')][ValidateRange(1,72)][int]$Hours=24,
    [Parameter(Mandatory,ParameterSetName='Smoke')][ValidateRange(1,300)][int]$SmokeSeconds,
    [ValidateRange(1,300)][int]$Interval=10,
    [ValidateSet('Tray','IdlePreview','Active')][string]$Mode='Active',
    [ValidateRange(1,2147483647)][int]$WatchId
)
$ErrorActionPreference='Stop'
$base=[IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath $Bin).Path)
$exe=Join-Path $base 'EgoDesktop.exe'
if(!(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'Select the test installation folder'}
$smoke=$PSCmdlet.ParameterSetName -eq 'Smoke'
$limit=if($smoke){$SmokeSeconds}else{$Hours*3600}
$identity=Join-Path $base 'host.pid'
if(!$WatchId -and (Test-Path -LiteralPath $identity)){
    $WatchId=[int](Get-Content -LiteralPath $identity -Raw)
    if($WatchId -le 0){throw 'Invalid host.pid'}
}
Add-Type -AssemblyName System.Windows.Forms
$target=New-Item -ItemType Directory -Force -Path "$PSScriptRoot\..\artifacts\monitor-$([guid]::NewGuid())"
Write-Host "Measurement files in $target"
$summary=[ordered]@{
    state='Interrupted';mode=$Mode;smoke=$smoke;requestedSeconds=$limit;intervalSeconds=$Interval
    version=(Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
    os=[Environment]::OSVersion.Version.ToString();processors=[Environment]::ProcessorCount
    hours=0;samples=0;sampleGaps=0;averageCpu=$null;peakPrivateMiB=0
    initialPrivateMiB=$null;privateGrowthMiB=$null;watchedGrowthMiB=$null
}
$watchKey=$null
$last=0.0
$totalCpu=0.0
$prev=@{}
$clock=[Diagnostics.Stopwatch]::StartNew()
try{
    while($true){
        $cpu=0.0
        $memory=0L
        $hosts=@{}
        $current=@{}
        foreach($process in Get-Process -Name 'EgoDesktop','Worker','EgoDesktop.Mcp' -ErrorAction SilentlyContinue){
            try{
                if(!$process.Path -or [IO.Path]::GetDirectoryName($process.Path) -ne $base){continue}
                $key="$($process.Id)-$($process.StartTime.Ticks)"
                $seconds=$process.TotalProcessorTime.TotalSeconds
                $private=$process.PrivateMemorySize64
                if($process.ProcessName -eq 'EgoDesktop' -and (!$WatchId -or $WatchId -eq $process.Id)){
                    $hosts[$key]=$private
                }
                $memory+=$private
                $current[$key]=$seconds
                if($prev.ContainsKey($key)){$cpu+=[Math]::Max(0.0,$seconds-$prev[$key])}
            }catch [InvalidOperationException]{}finally{$process.Dispose()}
        }
        if(!$watchKey){
            if($hosts.Count -ne 1){throw 'Expected one running host. Check host.pid or specify -WatchId.'}
            $watchKey=@($hosts.Keys)[0]
            $initialWatched=$hosts[$watchKey]
            $summary.initialPrivateMiB=$memory/1MB
        }
        if(!$hosts.ContainsKey($watchKey)){throw 'The watched host stopped or restarted.'}
        $now=$clock.Elapsed.TotalSeconds
        if(!$prev.Count){$start=$now}
        $elapsed=$now-$start
        $gap=$elapsed-$last
        $percent=$null
        if($prev.Count){
            if($gap -gt 2*$Interval){$summary.sampleGaps++}
            $percent=100*$cpu/$gap/$summary.processors
            $totalCpu+=$cpu
            $summary.averageCpu=100*$totalCpu/$elapsed/$summary.processors
        }
        $summary.peakPrivateMiB=[Math]::Max([double]$summary.peakPrivateMiB,$memory/1MB)
        $summary.privateGrowthMiB=$memory/1MB-$summary.initialPrivateMiB
        $summary.watchedGrowthMiB=($hosts[$watchKey]-$initialWatched)/1MB
        $summary.hours=$elapsed/3600
        $power=[Windows.Forms.SystemInformation]::PowerStatus
        [pscustomobject]@{
            utc=[DateTime]::UtcNow.ToString('o');mode=$Mode;cpuPercent=$percent;privateMiB=$memory/1MB
            watchedPrivateMiB=$hosts[$watchKey]/1MB;processes=$current.Count;gapSeconds=$gap
            power=$power.PowerLineStatus.ToString();battery=$power.BatteryLifePercent
        } | Export-Csv "$target\samples.csv" -NoTypeInformation -Append
        $summary.samples++
        if($elapsed -ge $limit){break}
        $prev=$current
        $last=$elapsed
        Start-Sleep -Milliseconds ([Math]::Ceiling(1000*[Math]::Min([double]$Interval,$limit-$elapsed)))
    }
    $summary.state=if($summary.sampleGaps){'Gaps'}elseif($smoke){'Smoke'}else{'Measured'}
}finally{
    $summary | ConvertTo-Json | Set-Content "$target\summary.json"
}
if($summary.sampleGaps){throw 'Sampling gaps detected. Inspect samples.csv and repeat the measurement.'}
$target.FullName
