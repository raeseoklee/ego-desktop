# Windows PowerShell 5.1. All host paths are derived locally, including result names.
param([Parameter(Mandatory)][guid]$Channel,[Parameter(Mandatory)][guid]$VMId)
$ErrorActionPreference='Stop'
$base=Join-Path $PSScriptRoot ('guests\'+$Channel.ToString('N'))
$remote=$null
$reason='VMAccess'
function Write-AtomicBytes([string]$Path,[byte[]]$Data) {
    $tmp=$Path+'.'+[guid]::NewGuid()
    [IO.File]::WriteAllBytes($tmp,$Data)
    if([IO.File]::Exists($Path)){[IO.File]::Replace($tmp,$Path,[NullString]::Value)}
    else{[IO.File]::Move($tmp,$Path)}
}
function Get-Control {
    $stream=[IO.File]::Open("$base\in\control.json",'Open','Read','Read,Delete')
    try{
        $reader=[IO.StreamReader]::new($stream)
        $value=$reader.ReadToEnd()
    }finally{$stream.Dispose()}
    $state=$value | ConvertFrom-Json
    if($state.Id -ne "$Channel" -or $state.Stop -or [DateTime]::UtcNow.Ticks-$state.Tick -gt 100000000){return}
    return $value
}
try {
    $vm=Hyper-V\Get-VM -Id $VMId
    if($vm.State -ne 'Running' -or !(Get-Control)){throw 'VM unavailable'}
    $reason='VMLogin'
    $credential=Get-Credential -Message ("Sign in to the test desktop on {0} ({1})" -f $vm.Name,$VMId)
    if(!$credential -or !(Get-Control)){throw 'Sign-in cancelled'}
    $remote=New-PSSession -VMId $VMId -Credential $credential
    $credential=$null
    $reason='VMDesktop'
    $dir=Invoke-Command -Session $remote -ArgumentList $Channel.ToString('N') -ScriptBlock {
        param($key)
        $ErrorActionPreference='Stop'
        $folder=Join-Path $env:TEMP "ego-$key"
        New-Item -Path $folder -ItemType Directory | Out-Null
        New-Item -Path "$folder\in","$folder\out" -ItemType Directory | Out-Null
        $folder
    }
    Copy-Item -LiteralPath "$PSScriptRoot\GuestWorker.exe" -Destination "$dir\GuestWorker.exe" -ToSession $remote
    if(!(Get-Control)){return}
    Invoke-Command -Session $remote -ArgumentList $dir,"$Channel" -ScriptBlock {
        param($folder,$id)
        $ErrorActionPreference='Stop'
        $user=[Security.Principal.WindowsIdentity]::GetCurrent().Name
        $sessions=@(Get-Process explorer -IncludeUserName | Where-Object UserName -eq $user |
            Select-Object -ExpandProperty SessionId -Unique)
        if($sessions.Count -ne 1 -or $sessions[0] -le 0){throw 'Sign in to one interactive desktop first'}
        $service=New-Object -ComObject Schedule.Service
        $service.Connect()
        $root=$service.GetFolder('\')
        $def=$service.NewTask(0)
        $def.Principal.UserId=$user
        $def.Principal.LogonType=3
        $def.Settings.ExecutionTimeLimit='PT0S'
        $def.Settings.DisallowStartIfOnBatteries=$false
        $def.Settings.StopIfGoingOnBatteries=$false
        $action=$def.Actions.Create(0)
        $action.Path="$folder\GuestWorker.exe"
        $action.Arguments="--vm-agent $id"
        $task=$root.RegisterTaskDefinition("EgoGuest-$id",$def,2,$user,$null,3)
        try{$null=$task.RunEx($null,4,$sessions[0],$null)}
        finally{$root.DeleteTask("EgoGuest-$id",0)}
    }
    $reason='VMBridge'
    $frame=0L
    $lastRun=''
    $delivered=''
    while($control=Get-Control){
        $request=''
        $run=''
        if([IO.File]::Exists("$base\in\request.json")){
            try{
                $stream=[IO.File]::Open("$base\in\request.json",'Open','Read','Read,Delete')
                try{$request=[IO.StreamReader]::new($stream).ReadToEnd()}finally{$stream.Dispose()}
            }
            catch [IO.IOException]{continue}
            $run=([guid](($request | ConvertFrom-Json).Run)).ToString()
            if($run -eq $lastRun){$request=''}
        }
        $reply=Invoke-Command -Session $remote -ArgumentList $dir,$control,$request,$run,$frame,$lastRun -ScriptBlock {
            param($folder,$control,$request,$run,$previousFrame,$previousRun)
            $ErrorActionPreference='Stop'
            function Write-CommandFile($file,$value){
                $tmp="$file.tmp"
                [IO.File]::WriteAllText($tmp,$value)
                if([IO.File]::Exists($file)){[IO.File]::Replace($tmp,$file,[NullString]::Value)}
                else{[IO.File]::Move($tmp,$file)}
            }
            if($previousRun -and $previousRun -ne $run){
                [IO.File]::WriteAllText("$folder\in\cancel-"+$previousRun.Replace('-',''),'')
                [IO.File]::Delete("$folder\out\$previousRun.json")
            }
            if(!$run){[IO.File]::Delete("$folder\in\request.json")}
            elseif($request){Write-CommandFile "$folder\in\request.json" $request}
            Write-CommandFile "$folder\in\control.json" $control
            $status="$folder\out\status.json"
            if(![IO.File]::Exists($status)){return}
            $text=[IO.File]::ReadAllText($status)
            $n=($text | ConvertFrom-Json).Frame
            $jpeg=''
            if($n -and $n -ne $previousFrame){
                $path="$folder\out\frame.jpg"
                if([IO.File]::Exists($path) -and [IO.FileInfo]::new($path).Length -le 2097152){
                    $jpeg=[Convert]::ToBase64String([IO.File]::ReadAllBytes($path))
                }
            }
            $result="$folder\out\$run.json"
            [pscustomobject]@{Status=$text;Frame=$n;Image=$jpeg;Ready=($run -and [IO.File]::Exists($result) -and [IO.FileInfo]::new($result).Length -le 100663296)}
        }
        $lastRun=$run
        if($reply -and (Get-Control)){
            if($reply.Image -and $reply.Image.Length -le 2796204){
                Write-AtomicBytes "$base\out\frame.jpg" ([Convert]::FromBase64String($reply.Image))
                $frame=$reply.Frame
            }elseif(!$reply.Frame){
                [IO.File]::Delete("$base\out\frame.jpg")
                $frame=0L
            }
            Write-AtomicBytes "$base\out\status.json" ([Text.Encoding]::UTF8.GetBytes($reply.Status))
            if($run -and $reply.Ready -and $delivered -ne $run){
                $dest="$base\out\$run.json"
                Copy-Item -LiteralPath "$dir\out\$run.json" -FromSession $remote -Destination "$dest.tmp"
                if((Get-Control) -and [IO.File]::Exists("$base\in\request.json")){
                    [IO.File]::Move("$dest.tmp",$dest)
                }else{[IO.File]::Delete("$dest.tmp")}
                $delivered=$run
            }
        }
        Start-Sleep -Milliseconds 250
    }
}catch{
    [IO.File]::WriteAllText("$base\failed",$reason)
    exit 1
}finally{
    if($remote){
        if($dir -and $remote.State -eq 'Opened'){
            Invoke-Command -Session $remote -ArgumentList $dir,$Channel.ToString('N'),$lastRun -ErrorAction SilentlyContinue -ScriptBlock {
                param($folder,$key,$previous)
                if($folder -ne (Join-Path $env:TEMP "ego-$key")){return}
                [IO.File]::Delete("$folder\in\request.json")
                [IO.File]::WriteAllText("$folder\in\control.json",'{"Stop":true}')
                if($previous){[IO.File]::Delete("$folder\out\$previous.json")}
                for($i=0;$i -lt 30;$i++){
                    try{[IO.File]::Delete("$folder\GuestWorker.exe");break}catch{Start-Sleep -Milliseconds 200}
                }
            }
        }
        Remove-PSSession $remote
    }
    [IO.File]::Delete("$base\out\frame.jpg")
    [IO.File]::Delete("$base\out\status.json")
}
