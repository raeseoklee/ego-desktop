# Simulate the dashboard record only inside a disposable test installation.
param(
    [Parameter(Mandatory)][string]$Folder,
    [ValidateSet('access.json','permission-grant.json','cleanup')][string]$File='access.json'
)
$ErrorActionPreference='Stop'
$dir=Get-Item -LiteralPath $Folder
$stage=[IO.Path]::GetFullPath("$PSScriptRoot\..\artifacts")
$temp=[IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath()))
if($dir.LinkType -or !(($dir.Parent.FullName -eq $temp -and $dir.Name -cmatch '^ego-mcp-test-[a-zA-Z0-9]{6}$') -or
   ($dir.Parent.FullName -eq $stage -and $dir.Name -match '^(fixture|focus)-[a-f0-9-]{36}$'))){
    throw 'Expected a temporary test installation'
}
$path=[IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($dir.FullName)).ToUpperInvariant()
$id=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($path)))
$subkey="Software\Ego Desktop\Approvals\$id"
if($File -eq 'cleanup'){
    [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey($subkey,$false)
    return
}
$hash=(Get-FileHash -LiteralPath (Join-Path $dir.FullName $File)).Hash
$key=[Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($subkey)
try{$key.SetValue($File,$hash)}finally{$key.Dispose()}
