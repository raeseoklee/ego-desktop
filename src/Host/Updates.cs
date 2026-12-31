#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

internal sealed record Release(Version Version,long Size,string Hash)
{
    public string Name=>$"EgoDesktop-{Version}-win-x64.exe";
    public string Page=>$"https://github.com/raeseoklee/ego-desktop/releases/tag/v{Version}";
    public string Download=>$"https://github.com/raeseoklee/ego-desktop/releases/download/v{Version}/{Name}";

    public static Release Parse(string json)
    {
        using var document=JsonDocument.Parse(json);
        var root=document.RootElement;
        var tag=root.GetProperty("tag_name").GetString()??"";
        if(!Regex.IsMatch(tag,@"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z") ||
           !Version.TryParse(tag[1..],out var v) || "v"+v!=tag ||
           root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean() ||
           !root.GetProperty("immutable").GetBoolean())throw new InvalidDataException();
        var asset=root.GetProperty("assets").EnumerateArray().Single(a=>
            a.GetProperty("name").GetString()==$"EgoDesktop-{v}-win-x64.exe");
        string digest=asset.GetProperty("digest").GetString()??"";
        long size=asset.GetProperty("size").GetInt64();
        if(asset.GetProperty("state").GetString()!="uploaded" || size is <=0 or >536870912 ||
            !Regex.IsMatch(digest,@"\Asha256:[a-fA-F0-9]{64}\z"))throw new InvalidDataException();
        var result=new Release(v,size,digest[7..]);
        if(asset.GetProperty("browser_download_url").GetString()!=result.Download)throw new InvalidDataException();
        return result;
    }
}

internal static class Updates
{
    public static readonly Version Current=new(typeof(Updates).Assembly.GetName().Version!.ToString(3));
    public static readonly string DisplayVersion=typeof(Updates).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? Current.ToString();
    // Release.Parse accepts stable releases only. The final version supersedes its own beta.
    internal static bool IsNewer(Version stable)=>stable>Current ||
        (stable==Current && DisplayVersion.StartsWith(Current+"-beta.",StringComparison.Ordinal));
    const string Endpoint="https://api.github.com/repos/raeseoklee/ego-desktop/releases/latest";
    static readonly HttpClient Client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
        Timeout=TimeSpan.FromMinutes(5),MaxResponseContentBufferSize=512*1024
    };
    static Updates(){Client.DefaultRequestHeaders.UserAgent.ParseAdd("EgoDesktop");}
    static string FileAt(string name)=>Path.Combine(AppContext.BaseDirectory,"updates."+name);
    public static bool Automatic {
        get=>!File.Exists(FileAt("off"));
        set{if(value)File.Delete(FileAt("off"));else File.WriteAllText(FileAt("off"),"");}
    }
    static bool Recent(string file)
    {
        var age=DateTime.UtcNow-File.GetLastWriteTimeUtc(file);
        return age>=TimeSpan.Zero && age<TimeSpan.FromDays(1);
    }
    // The cache only drives notifications. Installation always uses fresh GitHub metadata.
    public static async Task<Release?> Check(bool manual,CancellationToken token)
    {
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        var cache=FileAt("json");
        FileStream? gate=null;
        while(gate==null){
            try{gate=File.Open(FileAt("lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);}
            catch(IOException e) when((e.HResult&0xffff)==32){await Task.Delay(250,limit.Token);}
        }
        using(gate){
            if(!manual){
                if(!Automatic)return null;
                if(Recent(cache) && new FileInfo(cache).Length<=512*1024){
                    try{return Release.Parse(File.ReadAllText(cache));}
                    catch(Exception e) when(e is not OutOfMemoryException){ /* refresh corrupt cache */ }
                }
            }
            var raw=await Client.GetStringAsync(Endpoint,limit.Token);
            var release=Release.Parse(raw);
            try{
                string temp=cache+"."+Guid.NewGuid().ToString("N");
                try{File.WriteAllText(temp,raw);File.Move(temp,cache,true);}
                finally{File.Delete(temp);}
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
            return release;
        }
    }

    public static async Task Monitor(Action<Release> notify,CancellationToken token)
    {
        try{
            await Task.Delay(3500,token);
            Version? shown=null;
            while(!token.IsCancellationRequested){
                try{
                    var release=await Check(false,token);
                    if(!token.IsCancellationRequested && Automatic && release!=null && IsNewer(release.Version) && release.Version!=shown){
                        notify(release);
                        shown=release.Version;
                    }
                }catch(Exception e) when(e is not OutOfMemoryException){ /* manual checks report errors */ }
                await Task.Delay(TimeSpan.FromHours(1),token);
            }
        }catch(OperationCanceledException){}
    }
    internal static bool AllowedRedirect(Uri url)=>url.IsAbsoluteUri && url.Scheme=="https" && url.IsDefaultPort &&
        url.UserInfo.Length==0 && url.Host is "release-assets.githubusercontent.com" or "objects.githubusercontent.com";

    internal static async Task CopyVerified(Stream source,Stream output,Release release,IProgress<double> progress,CancellationToken token)
    {
        var buffer=new byte[81920];
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long total=0,last=-1;
        int n;
        while((n=await source.ReadAsync(buffer,token))>0){
            total+=n;
            if(total>release.Size)throw new InvalidDataException();
            hash.AppendData(buffer,0,n);
            await output.WriteAsync(buffer.AsMemory(0,n),token);
            long percent=100*total/release.Size;
            if(percent!=last)progress.Report(last=percent);
        }
        if(total!=release.Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(release.Hash,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException();
    }

    public static async Task<string> Download(Release offered,IProgress<double> progress,CancellationToken token)
    {
        var release=await Check(true,token);
        if(release==null || release!=offered || !IsNewer(release.Version))throw new InvalidDataException();
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromMinutes(5));
        var url=new Uri(release.Download);
        for(int i=0;i<3;i++){
            using var response=await Client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,limit.Token).ConfigureAwait(false);
            if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308){
                url=response.Headers.Location??throw new InvalidDataException();
                if(!AllowedRedirect(url))throw new InvalidDataException();
                continue;
            }
            if(response.StatusCode!=System.Net.HttpStatusCode.OK ||
               response.Content.Headers.ContentLength is long length && length!=release.Size)throw new InvalidDataException();
            var dir=Directory.CreateTempSubdirectory("EgoDesktop-");
            string file=Path.Combine(dir.FullName,release.Name);
            try{
                using var input=await response.Content.ReadAsStreamAsync(limit.Token);
                using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
                    await CopyVerified(input,output,release,progress,limit.Token);
                // Preserve Windows internet-zone checks for the unsigned interactive installer.
                File.WriteAllText(file+":Zone.Identifier","[ZoneTransfer]\r\nZoneId=3\r\n");
                return file;
            }catch{Discard(file);throw;}
        }
        throw new InvalidDataException();
    }
    public static void Discard(string file)
    {
        try{File.Delete(file);Directory.Delete(Path.GetDirectoryName(file)!,false);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
    }
    public static bool Busy()
    {
        if(Resolution.HostId()!=0 || Routes.Load().Guests.Length>0)return true;
        foreach(string name in new[]{"EgoDesktop.Mcp","Worker"}){
            foreach(var p in Process.GetProcessesByName(name)){
                using(p){
                    try{
                        if(string.Equals(p.MainModule?.FileName,Resolution.FileAt(name+".exe"),StringComparison.OrdinalIgnoreCase))return true;
                    }catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
                }
            }
        }
        return false;
    }
}
