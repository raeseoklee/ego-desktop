#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

static class ReportStore
{
    // Never recursively remove run directories. Ignore unrelated content and links.
    static readonly Regex Known=new(@"^(report\.html|events\.log|steps\.json|done|cancel|summary\.json|scenario\.json|screen-\d+\.png|frame-\d+\.jpg)$",
        RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    static bool Linked(FileSystemInfo entry)=>(entry.Attributes&FileAttributes.ReparsePoint)!=0;
    public static IEnumerable<DirectoryInfo> Completed(string root)
    {
        foreach(var dir in new DirectoryInfo(root).EnumerateDirectories()){
            if(!Guid.TryParseExact(dir.Name,"D",out _) || Linked(dir))continue;
            var done=new FileInfo(Path.Combine(dir.FullName,"done"));
            var report=new FileInfo(Path.Combine(dir.FullName,"report.html"));
            if(done.Exists && report.Exists && !Linked(done) && !Linked(report))yield return dir;
        }
    }
    public static int Purge(string root,int days)
    {
        if(days<0)throw new ArgumentOutOfRangeException(nameof(days));
        var cutoff=DateTime.UtcNow.AddDays(-days);
        int count=0;
        foreach(var dir in Completed(root)){
            if(File.GetLastWriteTimeUtc(Path.Combine(dir.FullName,"done"))>cutoff)continue;
            var files=dir.EnumerateFiles().Where(f=>Known.IsMatch(f.Name) && !Linked(f)).ToList();
            if(Linked(dir))continue;
            foreach(var file in files.OrderBy(f=>f.Name is "done" or "report.html")){
                if(Linked(dir) || Linked(file))break;
                file.Delete();
            }
            if(!Linked(dir) && !dir.EnumerateFileSystemInfos().Any())dir.Delete(false);
            count++;
        }
        return count;
    }
    public static void Prune()
    {
        try{
            int days=DesktopPolicy.Load().KeepDays;
            if(days>0)Purge(AppContext.BaseDirectory,days);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException){
            System.Diagnostics.Trace.WriteLine("Report cleanup skipped: "+e.GetType().Name);
        }
    }
}
