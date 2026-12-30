using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

// Runs beside the self-contained worker in a dedicated guest directory.
// Never accept executable paths or output filenames from the transport itself.
partial class Worker
{
    static void Guest(string mode,Guid channel)
    {
        var sandbox=mode!="--vm-agent";
        var root=AppContext.BaseDirectory;
        if(session<=0 || channel==Guid.Empty)return;
        if(sandbox && !Environment.UserName.Equals("WDAGUtilityAccount",StringComparison.OrdinalIgnoreCase))return;
        if(mode=="--sandbox"){
            if(!string.Equals(root.TrimEnd('\\'),@"C:\EgoInput",StringComparison.OrdinalIgnoreCase))return;
            string local=Path.Combine(Path.GetTempPath(),"ego-"+channel.ToString("N"));
            if(Directory.Exists(local))return;
            Directory.CreateDirectory(local);
            string exe=Path.Combine(local,"GuestWorker.exe");
            File.Copy(Environment.ProcessPath,exe);
            using var spawned=Process.Start(new ProcessStartInfo(exe,"--sandbox-agent "+channel){UseShellExecute=false});
            return;
        }
        if(new DirectoryInfo(root).Name!="ego-"+channel.ToString("N"))return;
        UsePhysicalPixels();
        Serve(root,sandbox?@"C:\EgoInput":Path.Combine(root,"in"),
            sandbox?@"C:\EgoOutput":Path.Combine(root,"out"),channel);
    }

    internal static void Serve(string root,string input,string output,Guid channel)
    {
        string In(string file)=>Path.Combine(input,file);
        string Out(string file)=>Path.Combine(output,file);
        var last=Stopwatch.StartNew();
        long tick=0,firstTick=0,frame=0,nextFrame=0,nextStatus=0;
        Guid previous=Guid.Empty;
        Process job=null;
        GuestRequest request=null;
        string work=null;
        long cancelAt=0;
        void Cancel(){
            if(job==null || job.HasExited)return;
            if(cancelAt==0){
                File.WriteAllText(Path.Combine(work,"cancel"),"");
                cancelAt=Environment.TickCount64;
            }else if(Environment.TickCount64-cancelAt>1500)job.Kill();
        }
        try{
            while(last.Elapsed.TotalSeconds<20){
                Thread.Sleep(120);
                GuestControl control;
                try{control=Exchange.Read<GuestControl>(In("control.json"),4096);}
                catch(IOException){if(last.Elapsed.TotalSeconds>6)Cancel();continue;}
                if(control.Id!=channel || control.Stop)break;
                if(firstTick==0)firstTick=control.Tick;
                if(control.Tick>tick){tick=control.Tick;last.Restart();}
                bool stale=tick<=firstTick || last.Elapsed.TotalSeconds>6;
                if(job!=null){
                    if(control.Pause || stale || tick>=request.Deadline || !File.Exists(In("request.json")) ||
                        File.Exists(In("cancel-"+request.Run.ToString("N"))))Cancel();
                    if(job.HasExited){
                        job.Dispose();job=null;
                        try{
                            if(cancelAt==0 && !control.Pause && !stale)
                                Exchange.Write(Out(request.Run+".json"),Collect(request,work));
                        }catch(Exception){
                            Exchange.Write(Out(request.Run+".json"),Failure(request,"Guest result unavailable or larger than 64 MiB"));
                        }finally{CleanRun(work);File.Delete(DesktopPolicy.FileName);}
                        nextStatus=0;
                    }
                }
                if(!stale && !control.Pause && job==null && File.Exists(In("request.json"))){
                    GuestRequest cmd;
                    try{cmd=Exchange.Read<GuestRequest>(In("request.json"),8*1024*1024);}
                    catch(FileNotFoundException){continue;}
                    if(cmd.Channel==channel && !File.Exists(In("cancel-"+cmd.Run.ToString("N"))) && cmd.Run!=Guid.Empty && cmd.Run!=previous && cmd.Deadline>tick){
                        previous=cmd.Run;
                        request=cmd;
                        work=Path.Combine(root,cmd.Run.ToString());
                        if(Directory.Exists(work))throw new InvalidDataException();
                        Directory.CreateDirectory(work);
                        try{
                            Exchange.Validate(cmd);
                            cmd.Policy.ForGuest().Save();
                            Exchange.Write(Path.Combine(work,"steps.json"),cmd.Steps);
                            cancelAt=0;
                            job=Process.Start(new ProcessStartInfo(Environment.ProcessPath,$"{session} 0 {cmd.Run}"){
                                UseShellExecute=false,CreateNoWindow=true
                            })??throw new InvalidOperationException();
                        }catch(Exception){
                            CleanRun(work);
                            File.Delete(DesktopPolicy.FileName);
                            Exchange.Write(Out(cmd.Run+".json"),Failure(cmd,"Guest rejected request"));
                        }
                        nextStatus=0;
                    }
                }
                long now=Environment.TickCount64;
                var size=Screen.PrimaryScreen.Bounds;
                if(!stale && control.Preview && now>=nextFrame){
                    nextFrame=now+650;
                    try{
                        using var desktop=new Bitmap(size.Width,size.Height);
                        using(var g=Graphics.FromImage(desktop))g.CopyFromScreen(size.Location,Point.Empty,size.Size);
                        double scale=Math.Min(1,Math.Min(1024d/size.Width,640d/size.Height));
                        using var small=new Bitmap(desktop,(int)(size.Width*scale),(int)(size.Height*scale));
                        string tmp=Out("frame.tmp");
                        small.Save(tmp,ImageFormat.Jpeg);
                        File.Move(tmp,Out("frame.jpg"),true);
                        frame++;
                        nextStatus=0;
                    }catch(Exception){frame=0;}
                }else if((stale || !control.Preview) && frame!=0){
                    File.Delete(Out("frame.jpg"));frame=0;
                }
                if(now>=nextStatus && !stale){
                    Exchange.Write(Out("status.json"),new GuestStatus(channel,tick,size.Width,size.Height,
                        control.Pause && job==null,job!=null,frame));
                    nextStatus=now+500;
                }
            }
        }finally{
            if(job!=null){
                Cancel();
                if(!job.WaitForExit(1800)){job.Kill();job.WaitForExit(2000);}
                job.Dispose();
                CleanRun(work);
            }
            File.Delete(Out("frame.jpg"));
            File.Delete(Out("status.json"));
            File.Delete(DesktopPolicy.FileName);
        }
    }

    static GuestResult Failure(GuestRequest req,string message)=>new(req.Channel,req.Run,message,
        new RunSummary("ego-desktop/1","STOP",0,[],0,0),[],[]);
    static GuestResult Collect(GuestRequest req,string work){
        var summary=Exchange.Read<RunSummary>(Path.Combine(work,"summary.json"),16384);
        summary.Validate();
        int remaining=64*1024*1024;
        byte[][] Images(string stem,int first,string extension,int limit){
            var images=new System.Collections.Generic.List<byte[]>();
            for(int i=first;i<first+limit;i++){
                string path=Path.Combine(work,stem+i+extension);
                if(!File.Exists(path))break;
                var data=Exchange.Bytes(path,remaining);
                remaining-=data.Length;
                images.Add(data);
            }
            return images.ToArray();
        }
        var log=System.Text.Encoding.UTF8.GetString(Exchange.Bytes(Path.Combine(work,"events.log"),1024*1024));
        return new(req.Channel,req.Run,log,summary,Images("screen-",1,".png",64),Images("frame-",0,".jpg",240));
    }
    static void CleanRun(string path){
        foreach(string name in new[]{"steps.json","cancel","events.log","done","summary.json","report.html","result"})
            File.Delete(Path.Combine(path,name));
        foreach(string pattern in new[]{"screen-*.png","frame-*.jpg"})
            foreach(var file in Directory.EnumerateFiles(path,pattern))File.Delete(file);
        if(!Directory.EnumerateFileSystemEntries(path).Any())Directory.Delete(path);
    }
}
