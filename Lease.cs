using System;
using System.IO;
using System.Threading;

// One automation batch or one interactive viewer per child desktop.
sealed class Lease : IDisposable
{
    readonly FileStream stream;
    readonly string pause;
    public Lease(int id, bool human = false)
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "session-" + id);
        pause = path + ".pause";
        if (!human) Check();
        stream = File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
    public void Check()
    {
        if (File.Exists(pause)) throw new OperationCanceledException("Control requested by user");
    }
    // The exclusive lease is also held by the viewer, probes and resolution checks.
    // Only an automation batch advertises activity. Windows removes the empty
    // marker when the worker exits, including on cancellation or a crash.
    static string Marker(int id)=>Path.Combine(AppContext.BaseDirectory,$"session-{id}.active");
    public static bool IsWorking(int id)=>id>0 && File.Exists(Marker(id));
    public static IDisposable MarkWorking(int id)
    {
        try {
            return new FileStream(Marker(id),FileMode.Create,FileAccess.Write,
                FileShare.Read|FileShare.Delete,1,FileOptions.DeleteOnClose);
        } catch(IOException){return null;}
          catch(UnauthorizedAccessException){return null;}
    }
    public void Dispose() { stream.Dispose(); }
}
