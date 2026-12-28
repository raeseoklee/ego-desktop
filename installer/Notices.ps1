param([Parameter(Mandatory)][string]$Stage,[Parameter(Mandatory)][string]$McpManifest)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
Copy-Item "$root\LICENSE","$root\THIRD-PARTY-NOTICES.md" $Stage
$target=New-Item -ItemType Directory -Path "$Stage\licenses" -Force
Copy-Item "$root\licenses\*" $target
$assets=Get-Content "$root\src\Mcp\obj\project.assets.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$folders=$assets.packageFolders.PSObject.Properties.Name
$manifests=@("$Stage\EgoDesktop.deps.json","$Stage\Worker.deps.json",$McpManifest)
$packages=foreach($file in $manifests){
    $deps=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach($entry in $deps.libraries.PSObject.Properties){
        if($entry.Name -match '^(EgoDesktop(\.Mcp)?|Worker)/'){continue}
        $entry.Name -replace '^runtimepack\.',''
    }
}
$inventory=foreach($key in ($packages | Sort-Object -Unique)){
    $id,$version=$key.Split('/')
    $dir=$folders | ForEach-Object {Join-Path $_ $key} | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
    if(!$dir){throw "Missing package metadata for $key"}
    $meta=([xml](Get-Content "$dir\$id.nuspec" -Raw -Encoding UTF8)).package.metadata
    $license=$meta.license.InnerText
    $commit=$meta.repository.commit
    if($id -in 'ModelContextProtocol','ModelContextProtocol.Core'){
        if($license -ne 'Apache-2.0' -or $commit -ne '4e4544d127659e0966aeaa404c12932cc0e1572f'){throw "Review SDK licensing for $key"}
        $terms='MCP-LICENSE'
    } elseif($license -eq 'MIT' -and $id -eq 'Microsoft.Extensions.AI.Abstractions' -and $commit -eq 'ec513f282588f3913b27da41b51bca01c333b3a7'){
        $terms='Extensions-LICENSE'
    } elseif($license -eq 'MIT' -and $meta.repository.url -eq 'https://github.com/dotnet/dotnet' -and $commit -in @(
        '70751fcf866e05a69b085a8d9e233b5da81aef80','d203efbcc95e6e682202de9bfe890a1bfd20a3f9','fad253f51b461736dfd3cd9c15977bb7493becef')){
        $terms='Runtime-MIT.txt'
        $notice=Get-ChildItem $dir -File -Filter 'THIRD-PARTY-NOTICES*'
        if($notice){
            $name="dotnet-$commit.txt"
            $dest=Join-Path $target $name
            if((Test-Path $dest) -and (Get-FileHash $dest).Hash -ne (Get-FileHash $notice.FullName).Hash){throw "Conflicting notices for $key"}
            Copy-Item $notice.FullName $dest
            $terms+=", $name"
        }
        if($id -eq 'Microsoft.NETCore.App.Runtime.win-x64'){Copy-Item "$dir\LICENSE.TXT" "$target\Runtime-MIT.txt"}
        if($id -eq 'Microsoft.WindowsDesktop.App.Runtime.win-x64'){
            Copy-Item "$dir\LICENSE" "$target\Desktop-MIT.txt"
            $terms='Desktop-MIT.txt'
        }
    } else {throw "Review license and notices for $key ($license)"}
    "$key | $license | $($meta.copyright) | $terms"
}
$inventory | Set-Content "$target\Packages.txt" -Encoding UTF8
foreach($file in 'MCP-LICENSE','MCP-THIRD-PARTY-NOTICES.txt','Inno-Setup.txt','Runtime-MIT.txt','Desktop-MIT.txt','Extensions-LICENSE','Extensions-THIRD-PARTY-NOTICES.TXT'){
    if(!(Test-Path "$target\$file" -PathType Leaf)){throw "Missing notice $file"}
}
