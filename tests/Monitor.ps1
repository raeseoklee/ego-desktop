# Passive measurements for a dedicated test installation. Never starts or stops a desktop.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Bin,
    [ValidateRange(1,72)][int]$Hours=24,
    [ValidateRange(1,300)][int]$Interval=10,
    [ValidateSet('Tray','IdlePreview','Active')][string]$Mode='Active'
)
$ErrorActionPreference='Stop'
$base=(Resolve-Path -LiteralPath $Bin).Path
if(!(Test-Path -LiteralPath "$base\EgoDesktop.exe")){throw 'Select the test installation folder'}
$target=New-Item -ItemType Directory -Force -Path "$PSScriptRoot\..\artifacts\monitor-$([guid]::NewGuid())"
$clock=[Diagnostics.Stopwatch]::StartNew()
$prev=@{}
$durations=[Collections.Generic.List[double]]::new()
$peak=0
$gaps=0
while($clock.Elapsed.TotalHours -lt $Hours){
    $cpu=0.0
    $memory=0L
    $found=$false
    $current=@{}
    $now=$clock.Elapsed.TotalSeconds
    foreach($process in Get-Process -Name 'EgoDesktop','Worker','EgoDesktop.Mcp' -ErrorAction SilentlyContinue){
        try{
            if(!$process.Path -or [IO.Path]::GetDirectoryName($process.Path) -ne $base){continue}
            if($process.ProcessName -eq 'EgoDesktop'){$found=$true}
            $key="$($process.Id)-$($process.StartTime.Ticks)"
            $memory+=$process.PrivateMemorySize64
            $current[$key]=$process.TotalProcessorTime.TotalSeconds
            if($prev.ContainsKey($key)){
                $cpu+=[Math]::Max(0,$current[$key]-$prev[$key])
            }
        }catch [InvalidOperationException]{}finally{$process.Dispose()}
    }
    if(!$found){throw "No live host at $base. Partial results in $target"}
    if($prev.Count -gt 0){
        $seconds=$now-$last
        if($seconds -gt 2*$Interval){$gaps++}
        $percent=100*$cpu/$seconds/[Environment]::ProcessorCount
        $durations.Add($percent)
        $peak=[Math]::Max([double]$peak,$memory/1MB)
        [pscustomobject]@{utc=[DateTime]::UtcNow.ToString('o');mode=$Mode;cpuPercent=$percent;privateMiB=$memory/1MB;processes=$current.Count;gapSeconds=$seconds} |
            Export-Csv "$target\samples.csv" -NoTypeInformation -Append
    }
    $prev=$current
    $last=$now
    Start-Sleep -Seconds $Interval
}
[pscustomobject]@{mode=$Mode;hours=$clock.Elapsed.TotalHours;samples=$durations.Count;averageCpu=($durations|Measure-Object -Average).Average;peakPrivateMiB=$peak;sampleGaps=$gaps} |
    ConvertTo-Json | Set-Content "$target\summary.json"
Write-Host $target
