using System.ComponentModel;
using System.Net;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;



public sealed partial class DesktopTools
{
    static string GuestInfo(Routes routes,DesktopPolicy policy){
        var link=routes.Link(routes.Selected);
        var state=link?.Status();
        return JsonSerializer.Serialize(new {
            paused=Activity.Blocked,backend=routes.Selected.ToString(),machine=link?.Label,matrix=routes.Matrix,resize=false,
            access=policy.Mode.ToString(),images=policy.Images.ToString(),recording=policy.Recording,maskPasswords=policy.MaskPasswords,
            parent=Parent,child=0,resolution=state==null?null:$"{state.Width}x{state.Height}",
            control=Activity.Blocked?"user":state==null?"offline":link!.Paused || state.Paused?"user":"agent",working=state?.Working
        });
    }

    static void Ready(GuestLink link){
        if(link.Paused || link.Status() is not {Paused:false,Working:false})
            throw new InvalidOperationException($"{link.Kind} offline, busy or under user control");
    }

    [McpServerTool(Name="scenario_matrix"),Description("Replay one reviewed scenario sequentially on 2 or 3 distinct dashboard-approved connected targets. Use backend Child, Sandbox or HyperV and per-target inputs as for scenario_run. First target is the baseline. Returns summaries and differences, without pixels. Requires user opt-in.")]
    public static async Task<string> Matrix(Guid id,ScenarioTarget[] targets,CancellationToken cancellationToken){
        if(targets is not {Length:2 or 3})throw new ArgumentException("Supply two or three targets");
        return await ReplayTargets(id,targets,null,cancellationToken);
    }
    internal static async Task<string> ReplayTargets(Guid id,ScenarioTarget[] targets,DashboardReplay? review,CancellationToken cancellationToken){
        bool matrix=targets is {Length:2 or 3};
        if(!matrix && (review==null || targets is not {Length:1}))throw new InvalidDataException();
        if(!await Gate.WaitAsync(0,cancellationToken))throw new InvalidOperationException("Busy");
        try{
            var routes=Routes.Load();
            if(matrix && !routes.Matrix)throw new UnauthorizedAccessException("Enable multi-environment runs in the dashboard");
            var template=LoadTemplate(id);
            if(review!=null && (review.Revision!=routes.Revision || review.Digest!=template.Digest()))
                throw new InvalidOperationException("Selection or template changed");
            var policy=DesktopPolicy.Load();
            var plans=new Dictionary<Backend,Step[]>();
            int child=Child();
            foreach(var target in targets){
                if(target==null || !Enum.TryParse<Backend>(target.backend,out var kind) ||
                   !Enum.IsDefined(kind) || kind.ToString()!=target.backend || plans.ContainsKey(kind))
                    throw new ArgumentException("Supply distinct Child, Sandbox or HyperV targets");
                if(!matrix && kind!=routes.Selected)throw new UnauthorizedAccessException();
                if(kind!=Backend.Child)Ready(routes.Require(kind));
                else if(matrix && routes.MatrixChild!=child || child==0 || File.Exists(Pause(child)))throw new InvalidOperationException("Child unavailable");
                var steps=template.Bind(target.inputs);
                Step.ValidateBatch(steps,true);
                policy.Target(kind).CheckAll(steps,kind!=Backend.Child);
                plans.Add(kind,steps);
            }
            using var gate=new FileStream(Path.Combine(Bin,"matrix.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
            var runs=new List<object>();
            RunSummary? first=null;
            foreach(var (kind,steps) in plans){
                cancellationToken.ThrowIfCancellationRequested();
                if(plans.ContainsKey(Backend.Child) && (Child()!=child || File.Exists(Pause(child))))
                    throw new OperationCanceledException("Child session changed");
                var runId=Guid.NewGuid();
                await Execute(routes,kind,steps,cancellationToken,matrix,runId);
                var summary=ReadLocal<RunSummary>(Path.Combine(Bin,runId.ToString(),"summary.json"));
                Exchange.Write(Path.Combine(Bin,runId.ToString(),"scenario.json"),new {id});
                runs.Add(new {runId,summary,difference=first==null?null:RunSummary.Compare(first,summary)});
                first??=summary;
            }
            return JsonSerializer.Serialize(new {id,runs});
        }finally{Gate.Release();}
    }

    static async Task<CallToolResult> Execute(Routes routes,Backend kind,Step[] steps,CancellationToken token,bool matrix,Guid? runId=null,AppConsent? consent=null){
        bool Allowed(){
            try{
                var now=Routes.Load();
                return !Activity.Blocked && (consent==null || consent.IsLive()) && now.Revision==routes.Revision && now.Selected==routes.Selected && (matrix?
                    routes.Matrix && now.Matrix && routes.MatrixChild==now.MatrixChild &&
                    (now.MatrixChild==0 || Child()==now.MatrixChild && !File.Exists(Pause(now.MatrixChild))) && routes.Guests.SequenceEqual(now.Guests) &&
                    now.Guests.All(g=>!g.Paused && g.Status() is {Paused:false}):
                    now.Selected==kind && now.Link(kind)==routes.Link(kind));
            }catch(Exception){return false;}
        }
        token.ThrowIfCancellationRequested();
        if(!Allowed())throw new OperationCanceledException("Environment approval changed");
        Activity.Note(Decision.Run,kind);
        var run=runId??Guid.NewGuid();
        if(kind==Backend.Child)return await RunWorker(steps,token,Allowed,run,consent);
        var link=routes.Require(kind);
        using var gate=new FileStream(Path.Combine(link.Folder,"dispatch.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
        Ready(link);
        var version=File.GetLastWriteTimeUtc(DesktopPolicy.FileName);
        var policy=DesktopPolicy.Load();
        if(consent!=null)policy=consent.Apply(policy);
        var cmd=new GuestRequest(link.Id,run,DateTime.UtcNow.AddSeconds(50).Ticks,policy.Target(kind),steps);
        Exchange.Validate(cmd);
        string reply=link.Output(run+".json");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(55));
        void Check(){
            timeout.Token.ThrowIfCancellationRequested();
            if(!Allowed() || link.Paused || link.Status() is not {Paused:false} ||
                File.GetLastWriteTimeUtc(DesktopPolicy.FileName)!=version)
                throw new OperationCanceledException("Guest disconnected, paused or settings changed");
        }
        Check();
        if(consent==null)Exchange.Write(link.Request,cmd);
        else consent.Dispatch(()=>{Check();Exchange.Write(link.Request,cmd);});
        try{
            // The relay can deliver a result one poll before the worker's idle heartbeat.
            // Keep the dispatch lock and all cancellation checks until both have arrived.
            while(!File.Exists(reply) || link.Status() is not {Working:false}){
                Check();
                await Task.Delay(140,timeout.Token);
            }
            var data=Exchange.Read<GuestResult>(reply,Exchange.MaxReply);
            Exchange.ValidateReply(cmd,data);
            Check();
            return StoreGuest(link,data);
        }catch{
            File.WriteAllText(link.Input("cancel-"+run.ToString("N")),"");
            throw;
        }finally{
            File.Delete(link.Request);
            File.Delete(reply);
        }
    }

    static CallToolResult StoreGuest(GuestLink link,GuestResult data){
        string dir=Path.Combine(Bin,data.Run.ToString());
        Directory.CreateDirectory(dir);
        string At(string name)=>Path.Combine(dir,name);
        var summary=data.Summary with {backend=link.Kind.ToString(),machine=link.Label};
        Exchange.Write(At("summary.json"),summary);
        File.WriteAllText(At("events.log"),data.Log);
        var result=new CallToolResult{IsError=summary.outcome!="PASS",
            Content=[new TextContentBlock{Text=$"runId={data.Run}\n{data.Log}"}]};
        var html=new System.Text.StringBuilder("<!doctype html><meta charset=utf-8><meta http-equiv=Content-Security-Policy content=\"default-src 'none'; img-src 'self'\"><title>Ego Desktop</title>");
        html.Append($"<h1>{link.Kind} · {WebUtility.HtmlEncode(link.Label)} · {summary.outcome}</h1><pre>{WebUtility.HtmlEncode(data.Log)}</pre>");
        void Image(string file,byte[] bytes){
            File.WriteAllBytes(At(file),bytes);
            html.Append($"<p><a href='{file}'>{file}</a></p><img loading=lazy width='80%' src='{file}'>");
        }
        for(int i=0;i<data.Screens.Length;i++){
            Image($"screen-{i+1}.png",data.Screens[i]);
            result.Content.Add(ImageContentBlock.FromBytes(data.Screens[i],"image/png"));
        }
        for(int i=0;i<data.Frames.Length;i++)Image($"frame-{i}.jpg",data.Frames[i]);
        File.WriteAllText(At("report.html"),html.ToString());
        File.WriteAllText(At("done"),result.IsError==true?"failed":"ok");
        return result;
    }
}
