#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed class PolicyReviewRequiredException(string message) : UnauthorizedAccessException(message);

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
    public string[]? SandboxApps {get;init;}
    public string[]? HyperVApps {get;init;}
    public Dictionary<string,string> Fingerprints {get;init;}=new();
    public MaskZone[] Masks {get;init;}=[];
    public DesktopPolicy Target(Backend kind)=>kind==Backend.Child?this:this with {
        Apps=[],Fingerprints=new(),GuestApps=(kind==Backend.Sandbox?SandboxApps:HyperVApps)??GuestApps,
        SandboxApps=null,HyperVApps=null
    };
    public DesktopPolicy ForGuest()=>this with {Apps=GuestApps,GuestApps=[],Fingerprints=new(),SandboxApps=null,HyperVApps=null};
    public static DesktopPolicy FirstUse=>Locked with {Mode=AccessMode.Restricted};
    public static DesktopPolicy Legacy => new(){Mode=AccessMode.Full,Images=ImageScope.Desktop,
        Recording=true,MaskPasswords=false,KeepDays=0,Apps=[]};
    public static DesktopPolicy Locked => new(){Mode=AccessMode.Observe,Images=ImageScope.Off,
        Recording=false,MaskPasswords=true,KeepDays=0,Apps=[]};

    static readonly JsonSerializerOptions Options=new(){
        WriteIndented=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        Converters={new JsonStringEnumConverter(allowIntegerValues:false)}
    };
    public static string FileName=>Path.Combine(AppContext.BaseDirectory,"access.json");
    public static DesktopPolicy Load()=>LoadApproved(FileName);
    internal static DesktopPolicy LoadApproved(string file)
    {
        var expected=DashboardApproval.Read(file);
        byte[]? data=null;
        try{data=Exchange.Bytes(file,1024*1024);}
        catch(FileNotFoundException) when(expected==null){return FirstUse;}
        catch(FileNotFoundException){}
        if(data==null || DashboardApproval.Digest(data)!=expected)
            throw new PolicyReviewRequiredException("Open Access & privacy in the dashboard. Review and save permissions before running automation.");
        return Parse(data);
    }
    internal static DesktopPolicy ReadForReview()=>Parse(Exchange.Bytes(FileName,1024*1024));
    static DesktopPolicy Parse(byte[] data)
    {
        var json=System.Text.Encoding.UTF8.GetString(data).TrimStart('\uFEFF');
        var policy=JsonSerializer.Deserialize<DesktopPolicy>(json,Options)??throw new InvalidDataException("Invalid access settings");
        policy.Validate();
        return policy;
    }
    public void Validate()
    {
        if(!Enum.IsDefined(Mode) || !Enum.IsDefined(Images) || KeepDays is <0 or >3650 ||
            Masks==null || Masks.Length>32 || Masks.Any(m=>m==null || !m.Valid) ||
            Fingerprints==null || Fingerprints.Count>128 || Fingerprints.Any(p=>p.Value==null || p.Value.Length!=64 || !p.Value.All(Uri.IsHexDigit)) ||
            GuestApps==null || GuestApps.Length>128 || SandboxApps?.Length>128 || HyperVApps?.Length>128 ||
            GuestApps.Concat(SandboxApps??[]).Concat(HyperVApps??[]).Any(p=>string.IsNullOrWhiteSpace(p) ||
                !Path.IsPathFullyQualified(p) || p.Length<4 || p[1]!=':' || p.IndexOf(':',2)>=0 || !p.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) ||
            Apps==null || Apps.Length>128 || Apps.Any(p=>string.IsNullOrWhiteSpace(p) || !Path.IsPathFullyQualified(p)) ||
            (Images==ImageScope.Desktop && (Mode!=AccessMode.Full || MaskPasswords)) ||
            (Images==ImageScope.Off && Recording))
            throw new InvalidDataException("Invalid access settings");
    }
    public void Save()=>SaveApproved(FileName);
    internal void SaveApproved(string file)
    {
        Validate();
        var data=JsonSerializer.SerializeToUtf8Bytes(this,Options);
        if(data.Length>1024*1024)throw new InvalidDataException("Access settings too large");
        DashboardApproval.Save(file,data);
    }
    // Disposable guest workers receive their own per-run policy from the parent.
    internal void SaveGuest(){
        Validate();
        File.WriteAllText(FileName,JsonSerializer.Serialize(this,Options));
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
    public static string Fingerprint(string path){
        using var input=new FileStream(ApprovedPath(path),FileMode.Open,FileAccess.Read,FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(input));
    }
    public void CheckApp(string? file)
    {
        if(Mode==AccessMode.Full)return;
        var approved=file==null?null:Apps.FirstOrDefault(path=>string.Equals(path,Path.GetFullPath(file),StringComparison.OrdinalIgnoreCase));
        if(approved==null || !string.Equals(approved,ApprovedPath(file!),StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("App not approved in dashboard access settings");
        if(Fingerprints.TryGetValue(approved,out var expected) && Fingerprint(approved)!=expected)
            throw new UnauthorizedAccessException("Executable changed. Review and re-add the application in Access settings.");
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

internal sealed record MaskZone(int X,int Y,int Width,int Height)
{
    [JsonIgnore] internal bool Valid=>X is >=0 and <16384 && Y is >=0 and <16384 &&
        Width is >0 and <=16384 && Height is >0 and <=16384 && X+Width<=16384 && Y+Height<=16384;
    public override string ToString()=>$"{X}, {Y}, {Width}, {Height}";
    internal static MaskZone Parse(string line){
        var fields=line.Split(',');
        if(fields.Length!=4 || fields.Any(f=>!int.TryParse(f,out _)))throw new InvalidDataException();
        var z=new MaskZone(int.Parse(fields[0]),int.Parse(fields[1]),int.Parse(fields[2]),int.Parse(fields[3]));
        return z.Valid?z:throw new InvalidDataException();
    }
}
