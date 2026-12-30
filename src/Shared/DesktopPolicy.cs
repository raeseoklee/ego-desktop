#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

enum AccessMode { Full, Restricted, Observe }
enum ImageScope { Off, Window, Desktop }

// User preferences constrain the cooperative tools. They are not an OS security boundary.
sealed record DesktopPolicy
{
    public required AccessMode Mode {get;init;}
    public required ImageScope Images {get;init;}
    public required bool Recording {get;init;}
    public required bool MaskPasswords {get;init;}
    public required int KeepDays {get;init;}
    public required string[] Apps {get;init;}
    public string[] GuestApps {get;init;}=[];
    public DesktopPolicy ForGuest()=>this with {Apps=GuestApps,GuestApps=[]};
    public static DesktopPolicy Legacy => new(){Mode=AccessMode.Full,Images=ImageScope.Desktop,
        Recording=true,MaskPasswords=false,KeepDays=0,Apps=[]};
    public static DesktopPolicy Locked => new(){Mode=AccessMode.Observe,Images=ImageScope.Off,
        Recording=false,MaskPasswords=true,KeepDays=0,Apps=[]};

    static readonly JsonSerializerOptions Options=new(){
        WriteIndented=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        Converters={new JsonStringEnumConverter(allowIntegerValues:false)}
    };
    public static string FileName=>Path.Combine(AppContext.BaseDirectory,"access.json");
    public static DesktopPolicy Load()
    {
        try{
            var policy=JsonSerializer.Deserialize<DesktopPolicy>(File.ReadAllText(FileName),Options);
            if(policy==null)throw new InvalidDataException("Invalid access settings");
            policy.Validate();
            return policy;
        }catch(FileNotFoundException){return Legacy;}
    }
    public void Validate()
    {
        if(!Enum.IsDefined(Mode) || !Enum.IsDefined(Images) || KeepDays is <0 or >3650 ||
            GuestApps==null || GuestApps.Length>128 || GuestApps.Any(p=>string.IsNullOrWhiteSpace(p) ||
                !Path.IsPathFullyQualified(p) || p.Length<4 || p[1]!=':' || p.IndexOf(':',2)>=0 || !p.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) ||
            Apps==null || Apps.Length>128 || Apps.Any(p=>string.IsNullOrWhiteSpace(p) || !Path.IsPathFullyQualified(p)) ||
            (Images==ImageScope.Desktop && (Mode!=AccessMode.Full || MaskPasswords)) ||
            (Images==ImageScope.Off && Recording))
            throw new InvalidDataException("Invalid access settings");
    }
    public void Save()
    {
        Validate();
        var tmp=FileName+"."+Guid.NewGuid().ToString("N");
        try{
            File.WriteAllText(tmp,JsonSerializer.Serialize(this,Options));
            File.Move(tmp,FileName,true);
        }finally{File.Delete(tmp);}
    }
    public static string ApprovedPath(string file)
    {
        if(!Path.IsPathFullyQualified(file) || file.Length<4 || file[1]!=':' ||
            file.IndexOf(':',2)>=0 || !file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Select a local executable");
        var path=Path.GetFullPath(file);
        var info=new FileInfo(path);
        if(!info.Exists || new DriveInfo(Path.GetPathRoot(path)!).DriveType!=DriveType.Fixed)
            throw new UnauthorizedAccessException("Select an installed local executable");
        for(FileSystemInfo? entry=info;entry!=null;entry=entry is FileInfo f?f.Directory:((DirectoryInfo)entry).Parent)
            if((entry.Attributes&FileAttributes.ReparsePoint)!=0)throw new UnauthorizedAccessException("Linked paths are not supported");
        var name=Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        if(name is "powershell" or "powershell_ise" or "pwsh" or "cmd" or "wscript" or "cscript" or "mshta"
            or "rundll32" or "regsvr32" or "wsl" or "wt" or "windowsterminal" or "conhost" or "explorer"
            or "msiexec" or "dotnet" or "node" or "python" or "pythonw" or "py" or "bash")
            throw new UnauthorizedAccessException("Choose an application, not a command host");
        return path;
    }
    public void CheckApp(string? file)
    {
        if(Mode==AccessMode.Full)return;
        if(file==null || !Apps.Contains(ApprovedPath(file),StringComparer.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("App not approved in dashboard access settings");
    }
    // Keep common editing/navigation chords. Reject shell modifiers and numeric aliases.
    static bool EditingChord(string? chord)
    {
        if(string.IsNullOrWhiteSpace(chord))return false;
        var parts=chord.ToUpperInvariant().Split('+');
        if(parts.Length>3 || parts.Take(parts.Length-1).Any(k=>k is not ("CONTROLKEY" or "SHIFTKEY"))
            || parts.Distinct().Count()!=parts.Length)return false;
        var key=parts[^1];
        if(key=="ESCAPE")return parts.Length==1;
        return key is "BACK" or "DELETE" or "TAB" or "RETURN" or "ENTER" or "SPACE"
            or "UP" or "DOWN" or "LEFT" or "RIGHT" or "HOME" or "END" or "PAGEUP" or "PAGEDOWN"
            || (key.Length==1 && key[0] is >= 'A' and <= 'Z')
            || (key.Length==2 && key[0]=='D' && char.IsAsciiDigit(key[1]));
    }
    public void Check(Step step,bool remote=false)
    {
        if(Mode==AccessMode.Observe && !step.ReadOnly)
            throw new UnauthorizedAccessException("Observe mode blocks input and launches");
        if(step.op is "launch" or "start"){
            if(Mode!=AccessMode.Full && (!string.IsNullOrEmpty(step.args) || step.op=="start"))
                throw new UnauthorizedAccessException("Restricted mode blocks arguments and background launches");
            if(remote && Mode!=AccessMode.Full){
                // The guest checks the actual file, fixed drive, reparse points and process image.
                if(!GuestApps.Contains(step.path,StringComparer.OrdinalIgnoreCase))
                    throw new UnauthorizedAccessException("Guest path not approved");
            }else CheckApp(step.path);
        }
        if(Mode==AccessMode.Restricted && step.op=="press" && !EditingChord(step.key))
            throw new UnauthorizedAccessException("Restricted mode supports editing and navigation keys only");
        if(step.op=="record" && !Recording)throw new UnauthorizedAccessException("Recording disabled");
        if(Images==ImageScope.Off && step.op is "capture" or "capture_window" or "record")
            throw new UnauthorizedAccessException("Images disabled");
        if(step.op=="capture" && Images!=ImageScope.Desktop)
            throw new UnauthorizedAccessException("Use capture_window under the current policy");
    }
    public void CheckAll(Step[] steps,bool remote=false)
    {
        foreach(var step in steps)Check(step,remote);
    }
}
