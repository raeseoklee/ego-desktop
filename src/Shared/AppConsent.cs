#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text.Json;

// Single-target launch approvals. No request is kept waiting for a human.
internal sealed record AppConsent(Guid Revision,Backend Kind,string Executable,long Expires,string? Hash=null,bool Once=false,int Owner=0)
{
    internal static string Pending=>Path.Combine(AppContext.BaseDirectory,"permission-request.json");
    internal static string Approval=>Path.Combine(AppContext.BaseDirectory,"permission-grant.json");
    internal bool Matches(Routes routes)=>Revision!=Guid.Empty && routes.Revision==Revision && routes.Selected==Kind &&
        Expires>DateTime.UtcNow.Ticks && !Activity.Blocked;
    internal bool IsLive(){
        if(Owner<=0)return false;
        try{
            using var process=System.Diagnostics.Process.GetProcessById(Owner);
            return !process.HasExited && process.StartTime.ToUniversalTime().Ticks<=Expires-TimeSpan.FromMinutes(Once?5:480).Ticks;
        }catch(Exception){return false;}
    }
    internal static AppConsent? Read(string file){
        try{return Exchange.Read<AppConsent>(file,16384);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException){return null;}
    }
    internal static bool Eligible(string file)=>!string.IsNullOrWhiteSpace(file) && file.Length is >3 and <=1024 &&
        char.IsAsciiLetter(file[0]) && file[1]==':' && file[2]=='\\' && !file.Any(c=>char.IsControl(c) || char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)
        && file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && !file[2..].Contains(':') && Path.GetFullPath(file)==file;

    internal AppConsent Grant(bool once){
        if(!Eligible(Executable) || !Matches(Routes.Load()))throw new InvalidOperationException();
        return this with {Owner=Environment.ProcessId,Hash=Kind==Backend.Child?DesktopPolicy.Fingerprint(Executable):null,Once=once,
            Expires=DateTime.UtcNow.AddMinutes(once?5:480).Ticks};
    }
    internal DesktopPolicy Apply(DesktopPolicy policy){
        if(policy.Mode!=AccessMode.Restricted || !Eligible(Executable))throw new UnauthorizedAccessException();
        if(Kind==Backend.Child){
            if(Hash==null || DesktopPolicy.Fingerprint(Executable)!=Hash)throw new UnauthorizedAccessException("App changed");
            var pins=new System.Collections.Generic.Dictionary<string,string>(policy.Fingerprints){[Executable]=Hash};
            return policy with {Apps=[..policy.Apps,Executable],Fingerprints=pins};
        }
        if(Kind==Backend.Sandbox)return policy with {SandboxApps=[..policy.SandboxApps??policy.GuestApps,Executable]};
        if(Kind==Backend.HyperV)return policy with {HyperVApps=[..policy.HyperVApps??policy.GuestApps,Executable]};
        throw new InvalidDataException();
    }
    static FileStream Lock()=>new(Approval+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
    internal void SaveApproval(){
        using var gate=Lock();
        if(!IsLive() || !Matches(Routes.Load()))throw new InvalidOperationException("Session changed");
        DashboardApproval.Save(Approval,JsonSerializer.SerializeToUtf8Bytes(this));
    }
    static AppConsent? Approved(){
        var digest=DashboardApproval.Read(Approval);
        if(digest==null)return null;
        try{
            var data=Exchange.Bytes(Approval,16384);
            return DashboardApproval.Digest(data)==digest?JsonSerializer.Deserialize<AppConsent>(data):null;
        }catch(FileNotFoundException){return null;}
    }
    // Serialize across all MCP processes. The child calls this only after taking the
    // input lease. For a guest the commit point is publishing the request to its relay.
    internal void Dispatch(Action send){
        using var gate=Lock();
        if(Approved()!=this || !IsLive() || !Matches(Routes.Load()))
            throw new UnauthorizedAccessException("Approval expired or already used");
        if(!Once){send();return;}
        var digest=DashboardApproval.Read(Approval);
        DashboardApproval.Set(Approval,null);
        try{send();}
        catch{
            // No launch or publication occurred. Keep the original deadline and identity.
            DashboardApproval.Set(Approval,digest);
            throw;
        }
        try{File.Delete(Approval);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
    }
    internal static AppConsent? Review(Routes routes,DesktopPolicy policy,Step[] steps){
        if(policy.Mode!=AccessMode.Restricted || routes.Revision==Guid.Empty || Activity.Blocked ||
            steps[0] is not {op:"launch",path:string path} || !string.IsNullOrEmpty(steps[0].args) ||
            steps.Count(s=>s.op=="launch")!=1 || !Eligible(path))return null;
        var paths=routes.Selected==Backend.Child?policy.Apps:policy.Target(routes.Selected).GuestApps;
        if(paths.Contains(path,StringComparer.OrdinalIgnoreCase))return null;
        if(routes.Selected==Backend.Child)DesktopPolicy.ApprovedPath(path);
        using var gate=Lock();
        var approved=Approved();
        if(approved!=null && approved.IsLive() && approved.Matches(routes) && approved.Executable==path){
            return approved;
        }
        var current=Read(Pending);
        if(current==null || !current.Matches(routes))
            Exchange.Write(Pending,new AppConsent(routes.Revision,routes.Selected,path,DateTime.UtcNow.AddMinutes(5).Ticks));
        Activity.Note(Decision.Rejected,routes.Selected);
        throw new UnauthorizedAccessException("Ask the user to review the app in the dashboard, then retry.");
    }
}
