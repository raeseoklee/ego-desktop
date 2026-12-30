using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using System.Windows.Automation;

partial class Worker
{
    static readonly Condition PublicElements=new AndCondition(
        new PropertyCondition(AutomationElement.IsPasswordProperty,false),
        new PropertyCondition(AutomationElement.IsOffscreenProperty,false));

    static AutomationElementCollection Elements(IntPtr window,Selector selector)
    {
        var terms=new List<Condition>{PublicElements,new PropertyCondition(AutomationElement.ProcessIdProperty,app.Id)};
        if(selector?.automationId!=null)terms.Add(new PropertyCondition(AutomationElement.AutomationIdProperty,selector.automationId));
        if(selector?.name!=null)terms.Add(new PropertyCondition(AutomationElement.NameProperty,selector.name));
        var root=AutomationElement.FromHandle(window);
        return root.FindAll(TreeScope.Descendants,new AndCondition(terms.ToArray()));
    }
    static bool Visible(AutomationElement node)
    {
        var info=node.Current;
        return info.ProcessId==app.Id && !info.IsPassword && !info.IsOffscreen && !info.BoundingRectangle.IsEmpty;
    }
    static string Kind(AutomationElement node)=>node.Current.ControlType.ProgrammaticName.Replace("ControlType.","");
    static void Describe(AutomationElement node)
    {
        var a=node.Current;
        var r=a.BoundingRectangle;
        Log(JsonSerializer.Serialize(new {controlType=a.ControlType.ProgrammaticName,automationId=a.AutomationId,name=a.Name,
            enabled=a.IsEnabled,x=(int)r.Left,y=(int)r.Top,width=(int)r.Width,height=(int)r.Height}));
    }
    static void Snapshot()
    {
        int count=0;
        foreach(AutomationElement node in Elements(Window(false),null)){
            CheckControl();
            try{
                if(!Visible(node))continue;
                if(++count>512){Log("Snapshot truncated at 512 elements");break;}
                Describe(node);
            }catch(ElementNotAvailableException){}
        }
    }
    static AutomationElement SingleElement(IntPtr window,Selector selector)
    {
        AutomationElement match=null;
        foreach(AutomationElement node in Elements(window,selector)){
            CheckControl();
            if(!Visible(node) || selector.controlType!=null && !string.Equals(Kind(node),
                selector.controlType.Replace("ControlType.","",StringComparison.OrdinalIgnoreCase),StringComparison.OrdinalIgnoreCase))continue;
            if(match!=null)throw new InvalidOperationException("Ambiguous selector. Specify a unique automationId, name and controlType.");
            match=node;
        }
        return match;
    }
    static T Pattern<T>(AutomationElement node,AutomationPattern pattern) where T:class
    {
        if(node.TryGetCurrentPattern(pattern,out var result) && result is T typed)return typed;
        throw new InvalidOperationException("Control does not support "+typeof(T).Name);
    }
    static bool Matches(AutomationElement node,Step s)
    {
        if(s.state=="absent")return node==null;
        if(node==null)return false;
        return s.state switch {
            null or "visible"=>true,
            "enabled"=>node.Current.IsEnabled,
            "disabled"=>!node.Current.IsEnabled,
            "checked" or "unchecked"=>Pattern<TogglePattern>(node,TogglePattern.Pattern).Current.ToggleState==
                (s.state=="checked"?ToggleState.On:ToggleState.Off),
            "value"=>Pattern<ValuePattern>(node,ValuePattern.Pattern).Current.Value==s.text,
            _=>false
        };
    }
    static void ElementAction(Step s)
    {
        bool mutating=s.op is "invoke" or "set_value" or "click";
        var clock=Stopwatch.StartNew();
        int limit=s.op=="wait_for"?(s.ms==0?5000:s.ms):0;
        while(true){
            var window=Window(mutating);
            try{
                var node=SingleElement(window,s.selector);
                if(s.op is "wait_for" or "assert_element"){
                    if(Matches(node,s))return;
                    if(limit==0)throw new InvalidOperationException("Element assertion failed");
                }else{
                    if(node==null)throw new InvalidOperationException("Element not found");
                    if(s.op=="find"){Describe(node);return;}
                    if(!Visible(node) || !node.Current.IsEnabled || Window(true)!=window)
                        throw new InvalidOperationException("Element unavailable or disabled");
                    if(s.op=="invoke"){
                        var invoke=Pattern<InvokePattern>(node,InvokePattern.Pattern);
                        CheckControl();
                        invoke.Invoke();
                    }else if(s.op=="set_value"){
                        var value=Pattern<ValuePattern>(node,ValuePattern.Pattern);
                        if(value.Current.IsReadOnly)throw new InvalidOperationException("Value is read-only");
                        CheckControl();
                        value.SetValue(s.text);
                    }else{
                        if(!node.TryGetClickablePoint(out var point))throw new InvalidOperationException("No clickable point");
                        var p=new Point((int)Math.Round(point.X),(int)Math.Round(point.Y));
                        if(Hit(p)!=window)throw new InvalidOperationException("Element covered");
                        var hit=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
                        while(hit!=null && !Automation.Compare(hit,node))hit=TreeWalker.RawViewWalker.GetParent(hit);
                        if(hit==null)throw new InvalidOperationException("Element covered");
                        PointerAction(s,p);
                    }
                    return;
                }
            }catch(ElementNotAvailableException) when(limit>0){}
            if(clock.ElapsedMilliseconds>=limit)throw new TimeoutException("Element wait timed out");
            Pause(Math.Min(150,Math.Max(1,limit-(int)clock.ElapsedMilliseconds)));
        }
    }
}
