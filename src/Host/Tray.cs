using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Host
{
    readonly NotifyIcon tray=new();
    System.Drawing.Icon agentIcon,manualIcon,workingIcon;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);
    static System.Drawing.Icon WorkingIcon(System.Drawing.Icon source)
    {
        using var image=source.ToBitmap();
        using(var g=Graphics.FromImage(image)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float d=image.Width*.45f;
            using var ink=new SolidBrush(Ui.Gdi(Palette.Ink));
            using var cyan=new SolidBrush(Color.FromArgb(104,224,255));
            g.FillEllipse(ink,image.Width-d,0,d,d);
            g.FillEllipse(cyan,image.Width-.85f*d,.15f*d,.7f*d,.7f*d);
        }
        var handle=image.GetHicon();
        try {return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(handle).Clone();}
        finally {DestroyIcon(handle);}
    }
    void BuildTray()
    {
        int size=(int)Math.Round(16*Ui.TrayScale());
        agentIcon=System.Drawing.Icon.ExtractIcon(Environment.ProcessPath,0,size)??System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath);
        workingIcon=WorkingIcon(agentIcon);
        using(var file=typeof(Host).Assembly.GetManifestResourceStream("Manual.ico")) manualIcon=new System.Drawing.Icon(file,size,size);
        ShowDriver(false);
        tray.ContextMenuStrip=BuildMenu();
        tray.DoubleClick+=delegate {ShowDesktop(false);};
        tray.BalloonTipClicked+=delegate{OpenHome();};
        var checks=new System.Threading.CancellationTokenSource();
        Loaded+=delegate{
            _=Updates.Monitor(release=>{
                tray.ShowBalloonTip(8000,"Ego Desktop",string.Format(Loc.Text("NewVersion"),release.Version),ToolTipIcon.Info);
            },checks.Token);
        };
        Closed+=delegate{checks.Cancel();};
    }
    void ShowDriver(bool user)
    {
        tray.Icon=user?manualIcon:working?workingIcon:agentIcon;
        tray.Text=user?Loc.Text("ManualTray"):working?"Ego Desktop · "+Loc.Text("Working"):"Ego Desktop";
    }
    Action RefreshMenu;
    ContextMenuStrip BuildMenu()
    {
        var look=new MenuLook();
        var menu=new ContextMenuStrip{Renderer=look,ShowImageMargin=false,BackColor=Ui.Gdi(Palette.Sheet)};
        var preview=menu.Items.Add("",null,delegate {ShowDesktop(false);});
        var control=menu.Items.Add("",null,delegate {RequestControl();});
        var giveBack=menu.Items.Add("",null,delegate {if(manual!=null) ReturnControl();});
        menu.Items.Add(new ToolStripSeparator());
        var open=menu.Items.Add("",null,delegate {OpenHome();});
        menu.Items.Add(new ToolStripSeparator());
        var close=menu.Items.Add("",null,delegate {if(manual==null){stopping=true;Close();}});
        Font normal=null,bold=null;
        double sized=0;
        void Prepare()
        {
            preview.Enabled=child!=0 && manual==null;
            control.Enabled=child!=0; // while driving, this brings the control window back
            giveBack.Enabled=manual!=null;
            close.Enabled=manual==null;
            double scale=Ui.TrayScale();
            int At(double v)=>(int)Math.Round(v*scale);
            if(sized!=scale) {
                sized=look.Scale=scale;
                normal=new Font("Malgun Gothic",At(14),System.Drawing.FontStyle.Regular,GraphicsUnit.Pixel);
                bold=new Font(normal,System.Drawing.FontStyle.Bold);
                menu.MinimumSize=new System.Drawing.Size(At(230),0);
                foreach(ToolStripItem item in menu.Items) {
                    item.AutoSize=false;
                    item.Margin=System.Windows.Forms.Padding.Empty;
                    item.Size=new System.Drawing.Size(At(230),At(item is ToolStripSeparator?11:35));
                }
                // The menu ignores its own padding, so the items carry it.
                preview.Margin=new System.Windows.Forms.Padding(0,At(3),0,0);
                close.Margin=new System.Windows.Forms.Padding(0,0,0,At(3));
            }
            foreach(ToolStripItem item in menu.Items) item.Font=item==(manual!=null?giveBack:preview)?bold:normal;
        }
        RefreshMenu=()=>{
            preview.Text=Loc.Text("Preview");
            control.Text=Loc.Text("TakeOver");
            giveBack.Text=Loc.Text("Return");
            open.Text=Loc.Text("Open");
            close.Text=Loc.Text("Disconnect");
        };
        RefreshMenu();
        Prepare();
        menu.Opening+=delegate {Prepare();};
        // Windows 11 rounds the corners and draws the edge itself.
        menu.HandleCreated+=delegate {
            Ui.Frame(menu.Handle,33,2);
            look.Framed=Ui.Frame(menu.Handle,34,Ui.Bgr(Palette.Edge));
        };
        return menu;
    }
    sealed class MenuLook : ToolStripRenderer
    {
        public bool Framed;
        public double Scale=1;
        int At(double v)=>(int)Math.Round(v*Scale);
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)=>e.Graphics.Clear(Ui.Gdi(Palette.Sheet));
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if(Framed) return;
            using var pen=new Pen(Ui.Gdi(Palette.Edge));
            e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if(!e.Item.Selected || !e.Item.Enabled) return;
            int d=At(8);
            var box=new Rectangle(At(5),0,e.Item.Width-2*At(5)-1,e.Item.Height-1);
            using var path=new GraphicsPath();
            path.AddArc(box.X,box.Y,d,d,180,90);path.AddArc(box.Right-d,box.Y,d,d,270,90);
            path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90);path.AddArc(box.X,box.Bottom-d,d,d,90,90);
            path.CloseFigure();
            using var fill=new SolidBrush(Ui.Gdi(Palette.Soft));
            var before=e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            e.Graphics.FillPath(fill,path);
            e.Graphics.SmoothingMode=before;
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)=>
            TextRenderer.DrawText(e.Graphics,e.Text,e.Item.Font,new Rectangle(At(17),0,e.Item.Width-At(34),e.Item.Height),
                Ui.Gdi(e.Item.Enabled?Palette.Ink:Palette.Muted),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen=new Pen(Ui.Gdi(Palette.Line));
            int y=e.Item.Height/2;
            e.Graphics.DrawLine(pen,At(12),y,e.Item.Width-At(12),y);
        }
    }
}
