# Measure only the isolated stdio server launched by this script.
param([string]$Bin="$PSScriptRoot\..\bin")
$ErrorActionPreference='Stop'
$root=New-Item -ItemType Directory -Path "$PSScriptRoot\..\artifacts\soak-$([guid]::NewGuid())"
$log="$root\result.txt"
$previous=$env:EGO_TEST_BIN
try{
    $env:EGO_TEST_BIN=(Resolve-Path -LiteralPath $Bin).Path
    $node=Start-Process node -ArgumentList 'tests/mcp.mjs','--soak' -WorkingDirectory "$PSScriptRoot\.." -WindowStyle Hidden -PassThru -RedirectStandardOutput $log -RedirectStandardError "$root\error.txt"
    $server=$null
    while(!$node.HasExited){
        if(!$server){
            $line=Get-Content $log | Where-Object {$_ -match '^SOAK_PID=\d+$'} | Select-Object -First 1
            if($line){$server=Get-Process -Id ([int]$line.Split('=')[1])}
        }
        if($server -and !$server.HasExited){
            $server.Refresh()
            [pscustomobject]@{time=[DateTime]::UtcNow.ToString('o');cpuSeconds=$server.CPU;privateMB=$server.PrivateMemorySize64/1MB;workingMB=$server.WorkingSet64/1MB;handles=$server.HandleCount;threads=$server.Threads.Count} |
                Export-Csv "$root\samples.csv" -Append -NoTypeInformation
        }
        Start-Sleep -Milliseconds 1000
    }
    $node.WaitForExit()
    if($node.ExitCode -or !(Select-String 'PASS offline soak' $log)){Get-Content "$root\error.txt";throw "Failed soak in $root"}
    Get-Content $log -Tail 2
    $data=Import-Csv "$root\samples.csv"
    if($data.Count -lt 60){throw 'Missing samples'}
    $data[0,30,60,-1] | Format-Table
    Write-Host $root
}finally{$env:EGO_TEST_BIN=$previous}
