#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

internal enum Backend { Child, Sandbox, HyperV }

internal sealed record GuestLink(Backend Kind,Guid Id,Guid Machine,string Label)
{
    internal string Folder=>Path.Combine(AppContext.BaseDirectory,"guests",Id.ToString("N"));
    internal string Input(string name)=>Path.Combine(Folder,"in",name);
    internal string Output(string name)=>Path.Combine(Folder,"out",name);
    internal string Pause=>Path.Combine(Folder,"pause");
    internal string Request=>Input("request.json");
    internal bool Paused=>File.Exists(Pause);
    internal GuestStatus? Status(){
        try{
            var state=Exchange.Read<GuestStatus>(Output("status.json"),4096);
            return state.Valid(Id,DateTime.UtcNow.Ticks)?state:null;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException){return null;}
    }
}

internal sealed record Routes([property:JsonRequired] Backend Selected,[property:JsonRequired] GuestLink[] Guests,[property:JsonRequired] bool Matrix,int MatrixChild=0,Guid Revision=default)
{
    internal static string Settings=>Path.Combine(AppContext.BaseDirectory,"environments.json");
    internal static Routes Load(){
        try{
            var config=Exchange.Read<Routes>(Settings,16384);
            config.Validate();
            return config;
        }catch(FileNotFoundException){return new(Backend.Child,[],false);}
    }
    internal void Validate(){
        if(MatrixChild<0 || !Enum.IsDefined(Selected) || Guests==null || Guests.Length>2 ||
           Guests.Any(g=>g==null || g.Kind is not (Backend.Sandbox or Backend.HyperV) ||
             g.Id==Guid.Empty || (g.Kind==Backend.HyperV)!=(g.Machine!=Guid.Empty) ||
             string.IsNullOrWhiteSpace(g.Label) || g.Label.Length>256 || g.Label.Any(char.IsControl)) ||
           Guests.Select(g=>g.Kind).Distinct().Count()!=Guests.Length ||
           Guests.Select(g=>g.Id).Distinct().Count()!=Guests.Length)
            throw new InvalidDataException("Invalid environment selection. Check the dashboard.");
    }
    internal void Save(){Validate();Exchange.Write(Settings,this);}
    internal GuestLink? Link(Backend kind)=>Guests.SingleOrDefault(g=>g.Kind==kind);
    internal GuestLink Require(Backend kind){
        var link=Link(kind);
        if(link==null || link.Status()==null)throw new InvalidOperationException("Start this environment in the dashboard.");
        return link;
    }
}

internal sealed record GuestControl(Guid Id,long Tick,bool Pause,bool Stop,bool Preview,bool Slow=false);
internal sealed record GuestStatus(Guid Id,long Tick,int Width,int Height,bool Paused,bool Working,long Frame)
{
    internal bool Valid(Guid id,long now)=>Id==id && Tick>0 && Tick<=now && now-Tick<TimeSpan.FromSeconds(10).Ticks &&
        Width is >0 and <=16384 && Height is >0 and <=16384 && Frame>=0;
}
internal sealed record GuestRequest(Guid Channel,Guid Run,long Deadline,DesktopPolicy Policy,Step[] Steps);
internal sealed record GuestResult(Guid Channel,Guid Run,string Log,RunSummary Summary,byte[][] Screens,byte[][] Frames);
internal static class Exchange
{
    internal const int MaxReply=96*1024*1024;
    internal static void Write<T>(string path,T value){
        var tmp=path+"."+Guid.NewGuid().ToString("N");
        try{
            using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                JsonSerializer.Serialize(file,value);
            File.Move(tmp,path,true);
        }finally{File.Delete(tmp);}
    }
    internal static byte[] Bytes(string path,int max){
        var info=new FileInfo(path);
        // Only a genuinely missing file may select legacy defaults.
        _=File.GetAttributes(path);
        if((info.Attributes&FileAttributes.ReparsePoint)!=0 ||
           (info.Directory!.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Unexpected link");
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
        if(file.Length<=0 || file.Length>max)throw new InvalidDataException("Unexpected transfer size");
        var data=new byte[(int)file.Length];
        file.ReadExactly(data);
        return data;
    }
    internal static T Read<T>(string path,int max)=>JsonSerializer.Deserialize<T>(Bytes(path,max))??throw new InvalidDataException();

    internal static void Validate(GuestRequest request){
        request.Policy.Validate();
        Step.ValidateBatch(request.Steps,!(request.Steps is [{op:"measure"}]));
        request.Policy.CheckAll(request.Steps,true);
    }
    internal static void ValidateReply(GuestRequest request,GuestResult result){
        if(result.Run!=request.Run || result.Channel!=request.Channel || result.Log==null || result.Log.Length>1024*1024 ||
           result.Summary==null || result.Screens==null || result.Frames==null)
            throw new InvalidDataException("Unexpected guest reply");
        var s=result.Summary;
        s.Validate();
        if(s.operations.Length>request.Steps.Length ||
           !s.operations.SequenceEqual(request.Steps.Take(s.operations.Length).Select(step=>step.op)) ||
           s.outcome=="PASS" && s.operations.Length!=request.Steps.Length ||
           result.Screens.Length>request.Steps.Count(step=>step.op is "capture" or "capture_window") ||
           result.Frames.Length!=s.frames || s.frames>240 ||
           s.frames>0 && (!request.Policy.Recording || !request.Steps.Any(step=>step.op=="record")) ||
           result.Screens.Any(b=>b==null || !b.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10})) ||
           result.Frames.Any(b=>b==null || !b.AsSpan().StartsWith(new byte[]{255,216,255})))
            throw new InvalidDataException("Guest artifacts do not match the request");
    }
}
