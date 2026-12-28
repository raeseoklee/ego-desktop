using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Markup;

static class Loc
{
    static readonly string preference=Resolution.FileAt("language.txt");
    static readonly Dictionary<string,string> english=Load("en"), korean=Load("ko");
    public static bool IsKorean { get; private set; }=Read();
    static Dictionary<string,string> Load(string code)
    {
        using var data=typeof(Loc).Assembly.GetManifestResourceStream(code+".json");
        return JsonSerializer.Deserialize<Dictionary<string,string>>(data);
    }
    public static string Text(string key)=>IsKorean && korean.TryGetValue(key,out var value)?value:english[key];

    static bool Read()
    {
        try {return File.Exists(preference) && File.ReadAllText(preference).Trim()=="ko";}
        catch(IOException){return IsKorean;}
        catch(UnauthorizedAccessException){return IsKorean;}
    }

    // The dashboard and the RDP host run in separate processes.
    public static bool Refresh()
    {
        bool next=Read();
        if(next==IsKorean)return false;
        IsKorean=next;
        return true;
    }
    public static bool Toggle()
    {
        try {
            File.WriteAllText(preference+".tmp",IsKorean?"en":"ko");
            File.Move(preference+".tmp",preference,true);
            IsKorean=!IsKorean;
            return true;
        } catch(IOException){return false;}
          catch(UnauthorizedAccessException){return false;}
    }
    public static void Apply(Window window)
    {
        window.Language=XmlLanguage.GetLanguage(IsKorean?"ko-KR":"en-US");
        foreach(string key in english.Keys) window.Resources["Loc."+key]=Text(key);
    }
}
