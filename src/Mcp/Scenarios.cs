using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

public sealed record ScenarioInput(int step,string value);

public sealed partial class DesktopTools
{
    private sealed record Template(string title,Step[] steps,int[] arguments)
    {
        public static Template Create(string title,Step[] steps)
        {
            if(string.IsNullOrWhiteSpace(title) || title.Length>80 || title.Any(char.IsControl))
                throw new ArgumentException("Use a title of 1 to 80 printable characters");
            Step.ValidateBatch(steps,true);
            DesktopPolicy.Load().CheckAll(steps);
            var arguments=steps.Select((s,i)=>(s,i)).Where(p=>p.s.op=="launch" && !string.IsNullOrEmpty(p.s.args))
                .Select(p=>p.i+1).ToArray();
            var stripped=steps.Select(s=>s with {
                text=null,key=null,args=null,pid=0,
                path=s.op is "launch" or "attach"?s.path:null
            }).ToArray();
            return new(title,stripped,arguments);
        }

        string? Field(Step s,int number)=>s.op switch{
            "attach"=>"pid",
            "launch" when arguments.Contains(number)=>"args",
            "press"=>"key",
            "type" or "set_value"=>"text",
            "wait_for" or "assert_element" when s.state=="value"=>"text",
            _=>null
        };

        public object Describe(Guid id)=>new {id,title,steps,
            requiredInputs=steps.Select((s,i)=>new {step=i+1,field=Field(s,i+1)}).Where(item=>item.field!=null)};
        public Step[] Bind(ScenarioInput[]? inputs)
        {
            var values=new Dictionary<int,string>();
            foreach(var input in inputs??[]){
                if(input==null || input.value==null || !values.TryAdd(input.step,input.value))
                    throw new ArgumentException("Supply each scenario input once");
            }
            var bound=new Step[steps.Length];
            for(int i=0;i<steps.Length;i++){
                var s=steps[i];
                if(s.text!=null || s.key!=null || s.pid!=0 || s.args!=null)
                    throw new InvalidDataException("Unexpected values in template");
                var field=Field(s,i+1);
                if(field==null){bound[i]=s;continue;}
                if(!values.Remove(i+1,out var value))throw new ArgumentException($"Step {i+1} needs {field}");
                bound[i]=field switch{
                    "text"=>s with {text=value},
                    "key"=>s with {key=value},
                    "args"=>s with {args=value},
                    "pid" when int.TryParse(value,out int pid)=>s with {pid=pid},
                    _=>throw new ArgumentException($"Invalid input for step {i+1}")
                };
            }
            if(values.Count!=0)throw new ArgumentException("Unexpected scenario inputs");
            return bound;
        }
    }

    static string Library=>Path.Combine(Bin,"scenarios");
    static void CheckLibrary()
    {
        if((File.GetAttributes(Library)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("Linked scenario folders are not supported");
    }
    static T ReadLocal<T>(string file)
    {
        var info=new FileInfo(file);
        if(!info.Exists || info.Length>512*1024 || (info.Attributes&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException("Missing or invalid local data");
        return JsonSerializer.Deserialize<T>(File.ReadAllText(file))??throw new InvalidDataException("Empty document");
    }
    static Template LoadTemplate(Guid id)
    {
        CheckLibrary();
        var template=ReadLocal<Template>(Path.Combine(Library,id.ToString("D")+".json"));
        if(template.steps is not {Length:>0 and <=64} || template.arguments==null || template.steps.Any(s=>s==null))
            throw new InvalidDataException("Invalid template");
        return template;
    }

    [McpServerTool(Name="scenario_save"),Description("Only on user request, save a local reusable desktop_run template without executing it. Titles, executable paths and selectors persist. Text, keys, args and PIDs must be supplied again when replaying.")]
    public static string SaveScenario(string title,Step[] steps)
    {
        var template=Template.Create(title,steps);
        var bytes=JsonSerializer.SerializeToUtf8Bytes(template);
        if(bytes.Length>512*1024)throw new InvalidDataException("Template too large");
        Directory.CreateDirectory(Library);
        CheckLibrary();
        var id=Guid.NewGuid();
        var file=Path.Combine(Library,id+".json");
        using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            stream.Write(bytes);
        return JsonSerializer.Serialize(template.Describe(id));
    }

    [McpServerTool(Name="scenario_list",ReadOnly=true),Description("List up to 100 recent local templates, or provide id to inspect the exact saved steps and required inputs before replay.")]
    public static string ListScenarios(Guid? id=null)
    {
        if(id.HasValue)return JsonSerializer.Serialize(LoadTemplate(id.Value).Describe(id.Value));
        var list=new List<object>();
        if(Directory.Exists(Library)){
            CheckLibrary();
            foreach(var file in new DirectoryInfo(Library).EnumerateFiles("*.json").OrderByDescending(f=>f.LastWriteTimeUtc).Take(100)){
                if(!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name),"D",out var key))continue;
                try{
                    var t=LoadTemplate(key);
                    list.Add(new {id=key,t.title,count=t.steps.Length});
                }catch(Exception e) when(e is IOException or InvalidDataException or JsonException or UnauthorizedAccessException){}
            }
        }
        return JsonSerializer.Serialize(list);
    }

    [McpServerTool(Name="scenario_run"),Description("Replay a reviewed local template under current permissions. Inspect it with scenario_list first. Supply inputs as {step: one-based step number, value: string}, including current PIDs as strings. Never supply credentials.")]
    public static Task<CallToolResult> Replay(Guid id,CancellationToken cancellationToken,ScenarioInput[]? inputs=null)
        =>Run(LoadTemplate(id).Bind(inputs),cancellationToken);

    [McpServerTool(Name="compare_runs",ReadOnly=true),Description("Compare two completed local runs by runId, including outcome, failed step, operation sequence, duration and frame count. Does not compare image pixels.")]
    public static string Compare(Guid baseline,Guid current)
    {
        RunSummary Read(Guid id){
            string folder=Path.Combine(Bin,id.ToString("D"));
            if(!File.Exists(Path.Combine(folder,"done")) || (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Run is not complete");
            var summary=ReadLocal<RunSummary>(Path.Combine(folder,"summary.json"));
            summary.Validate();
            return summary;
        }
        return JsonSerializer.Serialize(RunSummary.Compare(Read(baseline),Read(current)));
    }
}
