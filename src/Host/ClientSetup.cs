#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

internal sealed record ClientSetup(string Name,string PathName,string Group)
{
    public override string ToString()=>Name;
    public static ClientSetup[] Detect(){
        var home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var app=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        ClientSetup[] candidates=[
            new("Claude Desktop",Path.Combine(app,"Claude","claude_desktop_config.json"),"mcpServers"),
            new("Cursor",Path.Combine(home,".cursor","mcp.json"),"mcpServers"),
            new("VS Code",Path.Combine(app,"Code","User","mcp.json"),"servers"),
            new("Codex",Path.Combine(home,".codex","config.toml"),"toml")
        ];
        return candidates.Where(c=>Directory.Exists(Path.GetDirectoryName(c.PathName))).ToArray();
    }

    public string Merge(string input,string command){
        if(!Path.IsPathFullyQualified(command))throw new ArgumentException("Expected an absolute path");
        if(Group=="toml"){
            if(input.Contains("ego-desktop",StringComparison.OrdinalIgnoreCase) || input.Contains("mcp_servers =",StringComparison.OrdinalIgnoreCase) ||
               input.Contains("\"\"\"") || input.Contains("'''"))throw new InvalidDataException();
            return input.TrimEnd()+"\n\n[mcp_servers.ego-desktop]\ncommand = "+JsonSerializer.Serialize(command)+"\n";
        }
        if(Group is not ("mcpServers" or "servers"))throw new InvalidDataException();
        // Refuse comments, duplicate keys and existing entries instead of rewriting them silently.
        var root=string.IsNullOrWhiteSpace(input)?new JsonObject():JsonNode.Parse(input,
            new JsonNodeOptions{PropertyNameCaseInsensitive=true},new JsonDocumentOptions{AllowDuplicateProperties=false})?.AsObject()??throw new InvalidDataException();
        if(!root.ContainsKey(Group))root[Group]=new JsonObject();
        var servers=root[Group]?.AsObject()??throw new InvalidDataException();
        if(servers.ContainsKey("ego-desktop"))throw new InvalidDataException();
        var entry=new JsonObject{["command"]=command,["args"]=new JsonArray()};
        if(Group=="servers")entry["type"]="stdio";
        servers.Add("ego-desktop",entry);
        return root.ToJsonString(new JsonSerializerOptions{WriteIndented=true})+"\n";
    }

    public void Register(string command){
        if(!File.Exists(command))throw new FileNotFoundException();
        var path=Path.GetFullPath(PathName);
        var dir=new DirectoryInfo(Path.GetDirectoryName(path)!);
        if(!dir.Exists || (dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
        var tmp=path+"."+Guid.NewGuid().ToString("N");
        try{
            using var held=File.Exists(path)?new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete):null;
            var original=held==null?Array.Empty<byte>():Exchange.Bytes(path,4*1024*1024);
            var input=new UTF8Encoding(false,true).GetString(original).TrimStart('\ufeff');
            File.WriteAllText(tmp,Merge(input,command));
            if(held==null)File.Move(tmp,path);
            else{
                if(!original.SequenceEqual(Exchange.Bytes(path,4*1024*1024)))throw new IOException();
                File.Replace(tmp,path,path+".ego-"+Guid.NewGuid().ToString("N")+".bak");
            }
        }finally{File.Delete(tmp);}
    }
}

internal sealed record Preferences(int Format,DesktopPolicy Policy,string Size,bool Korean,bool AutoCheck)
{
    internal void Validate(){
        if(Format!=1 || Policy==null || Size==null || !Resolution.Try(Size,out _))throw new InvalidDataException();
        Policy.Validate();
    }
}
