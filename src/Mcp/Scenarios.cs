using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

public sealed partial class DesktopTools
{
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

    [McpServerTool(Name="run_details",ReadOnly=true),Description("Read a completed local run summary and the failed operation. Returns no screenshots or input text.")]
    public static string Details(Guid runId){
        var path=Path.Combine(Bin,runId.ToString());
        if(!File.Exists(Path.Combine(path,"done")))throw new InvalidDataException("Incomplete run");
        var summary=Exchange.Read<RunSummary>(Path.Combine(path,"summary.json"),16384);
        summary.Validate();
        return JsonSerializer.Serialize(new {runId,summary,failedOperation=summary.failedStep>0?summary.operations[summary.failedStep-1]:null});
    }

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
