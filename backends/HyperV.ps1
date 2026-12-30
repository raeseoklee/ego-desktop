[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$VMName,
    [Parameter(Mandatory)][pscredential]$Credential,
    [Parameter(Mandatory)][string]$Package,
    [Parameter(Mandatory)][string]$Results,
    [Parameter(Mandatory)][guid]$Run
)
$ErrorActionPreference='Stop'
# Never create, start, revert or shut down a VM. Resolve the exact VM without wildcard matching.
$vm=Hyper-V\Get-VM | Where-Object Name -eq $VMName
if (@($vm).Count -ne 1 -or $vm.State -ne 'Running') {throw 'Select one running test VM'}
$remote=New-PSSession -VMId $vm.VMId -Credential $Credential
try {
    $guest=Invoke-Command -Session $remote -ArgumentList "$Run" -ScriptBlock {
        param($run)
        $ErrorActionPreference='Stop'
        $user=[Security.Principal.WindowsIdentity]::GetCurrent().Name
        $shells=@(Get-Process -Name explorer -IncludeUserName -ErrorAction SilentlyContinue | Where-Object UserName -eq $user)
        $sessions=@($shells.SessionId | Sort-Object -Unique)
        if ($sessions.Count -ne 1 -or $sessions[0] -le 0) {throw 'Sign into one interactive test desktop with the same guest account first.'}
        $folder=Join-Path $env:TEMP "ego-$run"
        if (Test-Path $folder) {throw 'Unexpected guest directory'}
        New-Item -ItemType Directory -Path "$folder\$run" -Force | Out-Null
        [pscustomobject]@{Dir=$folder;Id=$sessions[0];User=$user}
    }
    $dir=$guest.Dir
    Copy-Item "$Package\access.json" -Destination "$dir\access.json" -ToSession $remote
    Copy-Item "$Package\Worker.exe" -Destination "$dir\Worker.exe" -ToSession $remote
    Copy-Item "$Package\steps.json" -Destination "$dir\$Run\steps.json" -ToSession $remote
    Invoke-Command -Session $remote -ArgumentList "$Run",$dir,$guest.Id,$guest.User -ScriptBlock {
        param($run,$dir,$sessionId,$user)
        $ErrorActionPreference='Stop'
        $scheduler=New-Object -ComObject Schedule.Service
        $scheduler.Connect()
        $root=$scheduler.GetFolder('\')
        $def=$scheduler.NewTask(0)
        $def.Principal.UserId=$user
        $def.Principal.LogonType=3
        $def.Settings.ExecutionTimeLimit='PT1M'
        $action=$def.Actions.Create(0)
        $action.Path="$dir\Worker.exe"
        $action.Arguments="$sessionId 0 $run"
        $task=$root.RegisterTaskDefinition("EgoGuest-$run",$def,2,$user,$null,3)
        try {
            $job=$task.RunEx($null,4,$sessionId,$null)
            $end=[DateTime]::UtcNow.AddSeconds(55)
            while (!(Test-Path "$dir\$run\done")) {
                if ([DateTime]::UtcNow -gt $end) {$job.Stop();throw 'Guest deadline exceeded'}
                Start-Sleep -Milliseconds 200
            }
        } finally {
            $root.DeleteTask("EgoGuest-$run",0)
            Remove-Item -LiteralPath "$dir\$run\steps.json" -ErrorAction SilentlyContinue
        }
    }
    foreach ($name in 'events.log','summary.json','report.html','screen-*.png','frame-*.jpg','done') {
        $files=Invoke-Command -Session $remote -ArgumentList "$dir\$Run",$name -ScriptBlock {
            param($folder,$pattern)
            Get-ChildItem -LiteralPath $folder -File -Filter $pattern | Select-Object -ExpandProperty Name
        }
        foreach ($file in $files) {
            if ($file -notmatch '^(events\.log|summary\.json|report\.html|screen-\d+\.png|frame-\d+\.jpg|done)$') {throw 'Unexpected artifact'}
            Copy-Item -LiteralPath "$dir\$Run\$file" -Destination $Results -FromSession $remote
        }
    }
    Invoke-Command -Session $remote -ArgumentList $dir,"$Run" -ScriptBlock {
        param($dir,$run)
        $expected=Join-Path $env:TEMP "ego-$run"
        if ([IO.Path]::GetFullPath($expected) -ne [IO.Path]::GetFullPath($dir)) {throw 'Unexpected cleanup directory'}
        Remove-Item -LiteralPath $dir -Recurse -Force
    }
} finally {Remove-PSSession $remote}
