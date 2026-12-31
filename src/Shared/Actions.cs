#nullable enable
using System;
using System.IO;
using System.Linq;

internal sealed class BatchTimeException(string message) : ArgumentException(message);

public sealed record Selector(string? automationId=null,string? name=null,string? controlType=null);

public sealed record Step(string op,string? path=null,string? args=null,int pid=0,
    int? x=null,int? y=null,string? text=null,string? key=null,int ms=0,
    int? toX=null,int? toY=null,int delta=0,Selector? selector=null,string? state=null)
{
    internal bool Pointer => op is "move" or "click" or "right_click" or "double_click" or "scroll" or "drag";
    internal bool ReadOnly => op is "measure" or "attach" or "wait" or "snapshot" or "find" or "assert_element"
        or "wait_for" or "capture" or "capture_window" or "record" or "stop_record";

    public void Validate()
    {
        if(ms is <0 or >30000 || path?.Length>32767 || args?.Length>32767 || text?.Length>8192 || key?.Length>128)
            throw new ArgumentException("Invalid delay or oversized field");
        if(Pointer && !(op=="click" && selector!=null)){
            if(x is null or <0 || y is null or <0)throw new ArgumentException("Supply non-negative x and y");
            if(op=="drag" && (toX is null or <0 || toY is null or <0 || ms>5000))
                throw new ArgumentException("Drag needs toX, toY and at most 5000 ms");
            if(op=="scroll" && (delta==0 || delta is <-120 or >120))
                throw new ArgumentException("Scroll delta must be signed wheel notches from -120 to 120 excluding zero");
        }
        if(selector!=null){
            if(op is not ("click" or "find" or "invoke" or "set_value" or "wait_for" or "assert_element")
                || x!=null || y!=null || (string.IsNullOrWhiteSpace(selector.automationId) && string.IsNullOrWhiteSpace(selector.name))
                || selector.automationId?.Length>512 || selector.name?.Length>1024 || selector.controlType?.Length>64)
                throw new ArgumentException("Use an exact name or automationId selector without coordinates");
        }
        switch(op){
            case "start": case "launch":
                if(string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
                    throw new ArgumentException("Use a fully qualified executable path");
                break;
            case "attach":
                if(pid<=0)throw new ArgumentException("Invalid PID");
                break;
            case "wait_for": case "assert_element":
                if(state is not (null or "visible" or "absent" or "enabled" or "disabled" or "checked" or "unchecked" or "value"))
                    throw new ArgumentException("Invalid element state");
                if(state=="value" && text==null)throw new ArgumentException("Provide the expected text");
                goto case "find";
            case "find": case "invoke": case "set_value":
                if(selector==null || op=="set_value" && text==null)throw new ArgumentException("Missing selector or value");
                break;
            case "press":
                if(string.IsNullOrWhiteSpace(key))throw new ArgumentException("Missing key chord");
                break;
            case "type":
                if(text==null)throw new ArgumentException("Missing text");
                break;
            case "measure": case "maximize": case "minimize": case "restore": case "focus": case "wait":
            case "snapshot": case "record": case "stop_record": case "capture": case "capture_window":
                break;
            default: if(!Pointer)throw new ArgumentException("Unsupported operation");break;
        }
    }

    public static void ValidateBatch(Step[] steps,bool mcp)
    {
        if(steps==null || steps.Length is <1 or >64 || steps.Any(s=>s==null))
            throw new ArgumentException("Supply 1 to 64 steps");
        if(mcp && (steps[0].op is not ("launch" or "attach") || steps.Any(s=>s.op is "start" or "measure")))
            throw new ArgumentException("Begin with launch or attach. Internal operations are unavailable.");
        foreach(var s in steps)s.Validate();
        if(mcp && steps.Where(s=>s.op=="wait").Sum(s=>s.ms)>=50000)
            throw new BatchTimeException("Explicit waits reach the 50-second batch limit. Split the steps across calls.");
    }
}
