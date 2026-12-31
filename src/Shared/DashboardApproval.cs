#nullable enable
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

// A second, per-user record prevents an ordinary document save from granting access.
// This does not protect against code that can write the user's registry or replace the app.
internal static class DashboardApproval
{
    internal static string KeyFor(string directory){
        string path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)).ToUpperInvariant();
        return @"Software\Ego Desktop\Approvals\"+Digest(Encoding.UTF8.GetBytes(path));
    }
    internal static string Digest(byte[] data)=>Convert.ToHexString(SHA256.HashData(data));
    internal static string? Read(string file){
        using var key=Registry.CurrentUser.OpenSubKey(KeyFor(Path.GetDirectoryName(file)!));
        return key?.GetValue(Path.GetFileName(file),null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    }
    internal static void Set(string file,string? digest){
        var path=KeyFor(Path.GetDirectoryName(file)!);
        using var key=digest==null?Registry.CurrentUser.OpenSubKey(path,true):Registry.CurrentUser.CreateSubKey(path);
        if(digest==null)key?.DeleteValue(Path.GetFileName(file),false);
        else (key??throw new IOException("Cannot record approval")).SetValue(Path.GetFileName(file),digest,RegistryValueKind.String);
    }
    internal static void Save(string file,byte[] data){
        var tmp=file+"."+Guid.NewGuid().ToString("N");
        try{
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))stream.Write(data);
            File.Move(tmp,file,true);
            // Bind the exact bytes approved in memory, never a second read of a mutable file.
            Set(file,Digest(data));
        }finally{File.Delete(tmp);}
    }
}
