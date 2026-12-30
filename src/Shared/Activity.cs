using System;
using System.Diagnostics;
using System.IO;

internal enum Decision { Connection, Disconnection, AccessChanged, Once, Session, MatrixAllowed, MatrixRevoked, Pause, Resume, Emergency, Unblock, Run, Rejected, ClientStart, ClientExit }

internal static class Activity
{
    static string Here(string file)=>Path.Combine(AppContext.BaseDirectory,file);
    internal static string Block=>Here("automation.pause");
    internal static bool Blocked=>File.Exists(Block);
    internal static void Check(){
        if(Blocked)throw new UnauthorizedAccessException("Automation paused in dashboard");
    }
    internal static string Log=>Here("control.log");
    // A bounded local diagnostic history. Never log process arguments, selectors, names or screenshots.
    internal static void Note(Decision action,Backend? kind=null){
        try{
            using var gate=new FileStream(Here("audit.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
            if(File.Exists(Log) && new FileInfo(Log).Length>512*1024)File.Move(Log,Log+".previous",true);
            File.AppendAllText(Log,$"{DateTime.UtcNow:O} {action} {kind}\n");
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
    }
    internal static FileStream Connect(){
        var stream=new FileStream(Here($"mcp-{Environment.ProcessId}.live"),FileMode.Create,FileAccess.Write,
            FileShare.Read|FileShare.Delete,1,FileOptions.DeleteOnClose);
        Note(Decision.ClientStart);
        return stream;
    }
    internal static int Clients(){
        int count=0;
        foreach(string file in Directory.EnumerateFiles(AppContext.BaseDirectory,"mcp-*.live")){
            if(!int.TryParse(Path.GetFileNameWithoutExtension(file).Substring(4),out int pid))continue;
            try{using var process=Process.GetProcessById(pid);if(!process.HasExited)count++;}
            catch(ArgumentException){}
        }
        return count;
    }
}
