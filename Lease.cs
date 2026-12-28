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
    public void Dispose() { stream.Dispose(); }
}
