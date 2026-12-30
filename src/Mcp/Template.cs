#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;

public sealed record ScenarioTarget(string backend,ScenarioInput[]? inputs=null);
internal sealed record DashboardReplay(Guid Id,string Digest,Guid Revision,ScenarioTarget[] Targets);
public sealed record ScenarioInput(int step,string value);

internal sealed record Template(string title,Step[] steps,int[] arguments)
{
    public static Template Create(string title,Step[] steps,DesktopPolicy? policy=null)
    {
        if(string.IsNullOrWhiteSpace(title) || title.Length>80 || title.Any(char.IsControl))
            throw new ArgumentException("Use a title of 1 to 80 printable characters");
        Step.ValidateBatch(steps,true);
        var kind=Routes.Load().Selected;
        (policy??DesktopPolicy.Load()).Target(kind).CheckAll(steps,kind!=Backend.Child);
        var arguments=steps.Select((s,i)=>(s,i)).Where(p=>p.s.op=="launch" && !string.IsNullOrEmpty(p.s.args))
            .Select(p=>p.i+1).ToArray();
        var stripped=steps.Select(s=>s with {
            text=null,key=null,args=null,pid=0,
            state=s.op is "wait_for" or "assert_element"?s.state:null,
            path=s.op is "launch" or "attach"?s.path:null
        }).ToArray();
        return new(title,stripped,arguments);
    }

    internal string? Field(Step s,int number)=>s.op switch{
        "attach"=>"pid",
        "launch" when arguments.Contains(number)=>"args",
        "press"=>"key",
        "type" or "set_value"=>"text",
        "wait_for" or "assert_element" when s.state=="value"=>"text",
        _=>null
    };

    internal static readonly JsonSerializerOptions Format=new(){
        Encoder=System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All),
        WriteIndented=true,DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingDefault,
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow
    };
    internal string Export()=>JsonSerializer.Serialize(this,Format);
    internal string Digest()=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)));
    internal static Template Parse(string json){
        var item=JsonSerializer.Deserialize<Template>(json,Format)??throw new InvalidDataException();
        if(string.IsNullOrWhiteSpace(item.title) || item.title.Length>80 || item.title.Any(char.IsControl) ||
            item.steps is not {Length:>0 and <=64} || item.steps.Any(s=>s==null) ||
            item.arguments==null || item.arguments.Length>64 || item.arguments.Distinct().Count()!=item.arguments.Length ||
            item.arguments.Any(i=>i<1 || i>item.steps.Length || item.steps[i-1].op!="launch"))
            throw new InvalidDataException("Invalid scenario");
        var dummy=item.steps.Select((s,i)=>new ScenarioInput(i+1,item.Field(s,i+1) switch{
            "key"=>"Enter","pid"=>"1",null=>"","args"=>"arg",_=>"text"})).Where(p=>p.value.Length>0).ToArray();
        Step.ValidateBatch(item.Bind(dummy),true);
        if(JsonSerializer.SerializeToUtf8Bytes(item).Length>512*1024)throw new InvalidDataException("Template too large");
        return item;
    }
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
