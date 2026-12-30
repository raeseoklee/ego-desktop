using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

// Dedicated child-only UI. No documents, shell commands or external dependencies.
class Fixture
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr handle,out int pid);
    [STAThread] static void Main(string[] args)
    {
        if(args.Length!=2 || !int.TryParse(args[0],out int target) || !int.TryParse(args[1],out int parent)
            || parent<=0 || target<=0 || target==parent || Process.GetCurrentProcess().SessionId!=target)return;
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        ApplicationConfiguration.Initialize();
        using var form=new Form{Text="Ego Desktop • child test",StartPosition=FormStartPosition.Manual,
            Location=new Point(20,20),ClientSize=new Size(620,440),FormBorderStyle=FormBorderStyle.FixedSingle,
            TopMost=true,AutoScaleMode=AutoScaleMode.None};
        var edit=new TextBox{Name="editor",AccessibleName="Editor",Bounds=new Rectangle(20,20,280,30)};
        var password=new TextBox{Name="password",AccessibleName="SecretField",UseSystemPasswordChar=true,
            Text="SYNTHETIC",Bounds=new Rectangle(320,20,260,30)};
        var submit=new Button{Name="submit",Text="Submit",Bounds=new Rectangle(20,68,150,48)};
        var status=new Label{Name="result",Text="Waiting",Bounds=new Rectangle(190,68,200,48)};
        var duplicate=new Button{Name="other",Text="Submit",Bounds=new Rectangle(420,68,150,48)};
        var board=new Panel{Name="board",BackColor=Color.SteelBlue,Bounds=new Rectangle(20,140,560,260)};
        form.Controls.AddRange([edit,password,submit,status,duplicate,board]);
        void Note(string action)=>File.AppendAllText("fixture.txt",action+Environment.NewLine);
        var last=new IntPtr(-1);
        void CheckFocus(){
            var current=GetForegroundWindow();
            if(current==last)return;
            last=current;
            GetWindowThreadProcessId(current,out int owner);
            File.AppendAllText("focus.log",$"{DateTime.Now:HH:mm:ss.fff} foreground={owner} fixture={Environment.ProcessId} active={form.ContainsFocus}\n");
        }
        form.Activated+=delegate {CheckFocus();};
        form.Deactivate+=delegate {CheckFocus();};
        submit.Click+=delegate {status.Text=edit.Text=="example"?"Passed":"Failed";Note("submit");};
        board.MouseDown+=(_,e)=>Note($"down {e.Button}");
        board.MouseUp+=(_,e)=>Note($"up {e.Button}");
        board.MouseDoubleClick+=delegate {Note("double");};
        board.MouseMove+=(_,e)=>{if(e.Button==MouseButtons.Left)Note("drag");};
        form.MouseWheel+=(_,e)=>Note("wheel "+e.Delta);
        board.MouseWheel+=(_,e)=>Note("wheel "+e.Delta);
        var time=Stopwatch.StartNew();
        var timer=new Timer {Interval=200};
        timer.Tick+=delegate {CheckFocus();if(time.Elapsed.TotalSeconds>90 || File.Exists("fixture.close"))form.Close();};
        form.Shown+=delegate {
            form.Activate();
            edit.Focus();
            CheckFocus();
            var p=board.PointToScreen(new Point(50,70));
            var secret=password.PointToScreen(new Point(password.Width/2,password.Height/2));
            File.WriteAllText("fixture.ready",$"{Environment.ProcessId},{p.X},{p.Y},{secret.X-form.Left},{secret.Y-form.Top}");
            timer.Start();
        };
        Application.Run(form);
    }
}
