using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
class Probe
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, int data, UIntPtr extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);

    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int mode);
    [STAThread]
    static void Main(string[] args)
    {
        int id = Process.GetCurrentProcess().SessionId;
        if (args.Length != 3 || id <= 0 || id.ToString() != args[0] || id.ToString() == args[1] || id == int.Parse(args[1])) return;
        string log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.Parse(args[2]) + ".log");
        Action<string> write = s => File.AppendAllText(log, DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine);
        write("Session " + id);
        Lease lease;
        try { lease = new Lease(id); } catch (Exception) { write("STOP busy"); return; }
        using (lease)
        {
            var form = new Form { Text = "ego-desktop | Input test", StartPosition = FormStartPosition.CenterScreen, TopMost = true };
            var button = new Button { Text = "Test", Dock = DockStyle.Top, Height = 70 };
            var field = new TextBox { Dock = DockStyle.Bottom };
            form.Controls.Add(button); form.Controls.Add(field);
            int clicks = 0, step = 0;
            button.Click += delegate { clicks++; field.Focus(); };
            var timer = new Timer { Interval = 500 };
            timer.Tick += delegate
            {
                try { lease.Check(); } catch (OperationCanceledException) { write("STOP manual"); form.Close(); return; }
                if (step > 0 && GetForegroundWindow() != form.Handle) { write("STOP focus"); form.Close(); return; }
                int n = step / 2;
                if (step % 2 == 0)
                {
                    if (clicks != n || field.Text != new string('7', n)) { write("FAIL input"); form.Close(); return; }
                    if (n == 20) { write("PASS 20 clicks + 20 keys"); form.Close(); return; }
                    Point p = button.PointToScreen(new Point(50 + n * 5, 30));
                    if (WindowFromPoint(p) != button.Handle || !SetCursorPos(p.X, p.Y) || Cursor.Position != p) { write("STOP pointer at " + p); form.Close(); return; }
                    if (WindowFromPoint(Cursor.Position) != button.Handle) { write("STOP target"); form.Close(); return; }
                    mouse_event(6, 0, 0, 0, UIntPtr.Zero);
                }
                else
                {
                    if (!field.Focused || clicks != n + 1) { write("FAIL click"); form.Close(); return; }
                    keybd_event(0x37, 0, 0, UIntPtr.Zero);
                    keybd_event(0x37, 0, 2, UIntPtr.Zero);
                    write("click " + clicks + " keys verified " + field.Text.Length);
                }
                step++;
            };
            form.Shown += delegate { ShowWindow(form.Handle, 9); form.TopMost = false; form.TopMost = true; form.Activate(); timer.Start(); };
            Application.Run(form);
        }
    }
}
