using System;
using System.IO;
using System.Globalization;
using System.Threading.Tasks;

internal readonly record struct Resolution(int Width, int Height)
{
    public override string ToString() => $"{Width}x{Height}";
    public static readonly string[] Presets = ["1024x768", "1280x720", "1280x800", "1366x768", "1440x900", "1600x900", "1920x1080", "1920x1200", "2560x1440", "3440x1440", "3840x2160"];
    public static readonly Resolution Default = new(1920, 1080);
    public static bool Try(string value, out Resolution result)
    {
        result = default;
        var parts = value.Trim().Replace('×', 'x').ToLowerInvariant().Split('x');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int w) || !int.TryParse(parts[1], out int h) ||
            w < 800 || h < 600 || w > 4096 || h > 4096 || (long)w * h > 8847360) return false;
        result = new(w, h);
        return true;
    }
    public static int HostId()
    {
        if (!int.TryParse(ReadPid(), out int pid)) return 0;
        try
        {
            using var p = System.Diagnostics.Process.GetProcessById(pid);
            using var current = System.Diagnostics.Process.GetCurrentProcess();
            if (p.SessionId == current.SessionId &&
                string.Equals(p.MainModule?.FileName, FileAt("EgoDesktop.exe"), StringComparison.OrdinalIgnoreCase)) return pid;
        }
        catch (Exception) { }
        return 0;
    }
    static string ReadPid() { try { return File.ReadAllText(FileAt("host.pid")); } catch (IOException) { return ""; } }
    public static string FileAt(string name) => Path.Combine(AppContext.BaseDirectory, name);
    public static Resolution Read(string name)
    {
        try { if (Try(File.ReadAllText(FileAt(name)), out var result)) return result; }
        catch (IOException) { }
        return Default;
    }
    public void Save(string name)
    {
        var path = FileAt(name);
        var tmp = path + "." + Guid.NewGuid().ToString("N");
        File.WriteAllText(tmp, ToString());
        File.Move(tmp, path, true);
    }
    public static (int Width, int Height) Fit(double availableWidth, double availableHeight, int width, int height)
    {
        var scale = Math.Min(availableWidth / width, availableHeight / height);
        return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }
}
