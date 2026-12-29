using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

static class PreviewFeed
{
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out int pid);
    [DllImport("wtsapi32.dll")] static extern bool WTSGetChildSessionId(out int id);

    // The buffer is borrowed until the presentation callback completes.
    public readonly record struct Frame(int PixelWidth,int PixelHeight,byte[] Pixels);

    public static async Task Read(int child,Func<Frame,Task> present,CancellationToken token,
        Func<bool> active=null,Func<int> interval=null)
    {
        using var current=Process.GetCurrentProcess();
        bool TargetValid()=>child>0 && child!=current.SessionId && WTSGetChildSessionId(out int active) && active==child;
        if(!TargetValid())return;
        Guid channel=Guid.NewGuid();
        string name="EgoPreview-"+channel;
        string exe=Resolution.FileAt("Worker.exe");
        using var pipe=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        dynamic scheduler=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true));
        scheduler.Connect();
        dynamic folder=scheduler.GetFolder(@"\");
        dynamic def=scheduler.NewTask(0);
        using var identity=WindowsIdentity.GetCurrent();
        def.Principal.UserId=identity.Name;
        def.Principal.LogonType=3;
        def.Settings.ExecutionTimeLimit="PT8H";
        def.Settings.DisallowStartIfOnBatteries=false;
        def.Settings.StopIfGoingOnBatteries=false;
        dynamic action=def.Actions.Create(0);
        action.Path=exe;
        action.Arguments=$"{child} {current.SessionId} {channel} --thumbnail";
        token.ThrowIfCancellationRequested();
        dynamic task=folder.RegisterTaskDefinition(name,def,2,identity.Name,null,3);
        dynamic instance=null;
        bool connected=false;
        try{
            if(!TargetValid())return;
            instance=task.RunEx(null,4,child,null);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(8000);
            await pipe.WaitForConnectionAsync(timeout.Token);
            if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out int pid))return;
            using var worker=Process.GetProcessById(pid);
            if(worker.SessionId!=child || !string.Equals(worker.MainModule?.FileName,exe,StringComparison.OrdinalIgnoreCase))return;
            connected=true;
            byte[] request={1},header=new byte[8],pixels=new byte[960*600*4];
            int unchanged=0;
            bool received=false;
            while(!token.IsCancellationRequested && TargetValid()){
                timeout.CancelAfter(3000);
                await pipe.WriteAsync(request,timeout.Token);
                await pipe.ReadExactlyAsync(header,timeout.Token);
                int w=BitConverter.ToInt32(header),h=BitConverter.ToInt32(header,4);
                bool same=w==0 && h==0 && received;
                if(same){
                    timeout.CancelAfter(Timeout.Infinite);
                    unchanged=Math.Min(unchanged+1,5);
                }else{
                    if(w is <1 or >960 || h is <1 or >600)return;
                    await pipe.ReadExactlyAsync(pixels.AsMemory(0,w*h*4),timeout.Token);
                    timeout.CancelAfter(Timeout.Infinite);
                    if(!TargetValid())return;
                    received=true;
                    unchanged=0;
                    await present(new Frame(w,h,pixels));
                }
                int minimum=interval?.Invoke()??250;
                int delay=unchanged<2?minimum:unchanged<5?500:1500;
                await Task.Delay(minimum,token);
                for(int elapsed=minimum;elapsed<delay && active?.Invoke()!=true;elapsed+=250)
                    await Task.Delay(250,token);
            }
        }finally{
            pipe.Dispose();
            if(!connected && instance!=null){
                try {instance.Stop();} catch(COMException) {}
            }
            folder.DeleteTask(name,0);
        }
    }
}
