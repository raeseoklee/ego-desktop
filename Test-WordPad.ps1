$ErrorActionPreference='Stop'
$path="$env:ProgramFiles\Windows NT\Accessories\wordpad.exe"
if (!(Test-Path $path)) {throw 'WordPad is not installed.'}
$doc="$PSScriptRoot\bin\ego-desktop-$([guid]::NewGuid().ToString('N').Substring(0,8)).rtf"
'{\rtf1\ansi }' | Set-Content -LiteralPath $doc -Encoding Ascii
$lines=@('ego-desktop','WordPad | Child session','마우스 클릭과 키보드 입력 테스트 12345')
$events=& "$PSScriptRoot\Invoke-Child.ps1" @(
    @{op='launch';path=$path;args='"'+$doc+'"'},
    @{op='maximize'},@{op='wait';ms=800},@{op='snapshot'},
    @{op='click';x=320;y=260},@{op='capture'},
    @{op='type';text=$lines[0]},@{op='press';key='Return'},
    @{op='type';text=$lines[1]},@{op='press';key='Return'},
    @{op='type';text=$lines[2]},@{op='press';key='ControlKey+S'},
    @{op='wait';ms=600},@{op='capture'}
)
$events | Select-String 'pid=|session=|ControlType.Document|png$'
Add-Type -AssemblyName System.Windows.Forms
$box=New-Object System.Windows.Forms.RichTextBox
try {
    $box.LoadFile($doc)
    if($box.Text.TrimEnd() -cne ($lines -join "`n")) {throw 'Saved text mismatch'}
    "PASS $doc"
} finally {$box.Dispose()}
