using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text.Json;
using System.Windows.Forms;

// Capture and input run on the same thread. Never sample after yielding control.
sealed class Evidence(string directory, int session)
{
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly List<long> frames = [];
    readonly List<string> actions = [];
    readonly List<string> operations=[];
    bool recording;
    long next;

    public void Begin(Step s)
    {
        operations.Add(s.op);
        string detail = s.op switch {
            "launch" => Path.GetFileName(s.path),
            "attach" => "PID " + s.pid,
            "click" => $"({s.x}, {s.y})",
            "type" => $"[{s.text?.Length} characters omitted]",
            "press" => "[key omitted]",
            "wait" => s.ms + " ms",
            _ => ""
        };
        actions.Add($"{clock.ElapsedMilliseconds,6} ms   {s.op} {detail}");
    }

    public void Record(bool enabled)
    {
        recording = enabled;
        next = 0;
    }

    public bool Due => recording && frames.Count < 240 && clock.ElapsedMilliseconds >= next;

    public void Sample(Func<Bitmap> capture)
    {
        if (!Due) return;
        long time = clock.ElapsedMilliseconds;
        next = time + 250;
        using var b=capture();
        b.Save(Path.Combine(directory, $"frame-{frames.Count}.jpg"), ImageFormat.Jpeg);
        frames.Add(time);
    }

    public void Finish(string error)
    {
        var outcome = error == null ? "PASS" : "STOP";
        int failedStep=error==null?0:actions.Count;
        var summary=new RunSummary("ego-desktop/1",outcome,failedStep,operations.ToArray(),clock.ElapsedMilliseconds,frames.Count);
        File.WriteAllText(Path.Combine(directory,"summary.json"),JsonSerializer.Serialize(summary));
        var steps = WebUtility.HtmlEncode(string.Join(Environment.NewLine, actions));
        var message = WebUtility.HtmlEncode(error);
        string report = $$"""
<!doctype html><html lang="en"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>ego-desktop | {{outcome}}</title>
<style>
body{max-width:1040px;margin:4vh auto;padding:0 4vw;font:16px/1.55 system-ui;color:#172638;background:#f4f7fa}
header,nav{display:flex;align-items:center;gap:1rem}h1{margin-right:auto;font-size:24px}
b{color:{{(error==null?"#096950":"#a83416")}}}pre,main{background:white;padding:18px;border:1px solid #cfdbe6;border-radius:10px;white-space:pre-wrap;overflow-wrap:anywhere}
img{display:block;width:100%;margin-bottom:12px}button{background:#174b7a;color:white;border:0;border-radius:5px;padding:8px 20px}input{flex:1}
</style>
<header><h1>ego-desktop / Session {{session}}</h1><b>{{outcome}}</b></header>
<p>{{DateTimeOffset.Now:u}} · {{clock.ElapsedMilliseconds}} ms · {{frames.Count}} frames · {{Environment.OSVersion.Version}}</p>
<p>Run <code>{{WebUtility.HtmlEncode(Path.GetFileName(directory))}}</code> · <a href="summary.json">Summary</a></p>
<b>{{(failedStep>0?"Step "+failedStep+" — ":"")}}{{message}}</b>
<main id="player" hidden><img id="frame" alt="Recorded desktop"><nav><button id="play">Play</button><input id="seek" type="range" min="0" value="0" aria-label="Frame"><output id="time"></output></nav></main>
<h2>Reproduction steps</h2><pre>{{steps}}</pre>
<p>Input text and launch arguments omitted. Frames and <a href="events.log">event logs</a> may contain sensitive content.</p>
<script>
const times={{JsonSerializer.Serialize(frames)}};
const el=id=>document.getElementById(id);
let timer=null;
function show(i){
  el('frame').src='frame-'+i+'.jpg';
  el('time').value=(times[i]/1000).toFixed(2)+' s';
  el('seek').value=i;
}
function stop(){clearTimeout(timer);timer=null;el('play').textContent='Play';}
function tick(i){
  show(i);
  if(i+1===times.length)return stop();
  timer=setTimeout(()=>tick(i+1),times[i+1]-times[i]);
}
if(times.length){
  el('player').hidden=false;
  el('seek').max=times.length-1;show(0);
  el('seek').oninput=e=>{stop();show(+e.target.value);};
  el('play').onclick=()=>{
    if(timer!==null)return stop();
    el('play').textContent='Pause';
    const i=+el('seek').value;
    tick(i===times.length-1?0:i);
  };
}
</script></html>
""";
        File.WriteAllText(Path.Combine(directory, "report.html"), report);
    }
}
