using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;

class Mask : Form {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint affinity);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc,int mode);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr dest,int x,int y,int w,int h,IntPtr src,int sx,int sy,int sw,int sh,uint op);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int value,int size);
    readonly ToolStripMenuItem style=new ToolStripMenuItem("遮挡效果");
    readonly System.Windows.Forms.Timer refresh=new System.Windows.Forms.Timer{Interval=50};
    int shade=1;
    Bitmap sample;
    bool ready;
    void SampleFrame(){
        ready=false;
        int step=new int[]{18,32,48,48}[shade];
        int w=Math.Max(1,Width/step),h=Math.Max(1,Height/step);
        if(sample==null || sample.Width!=w || sample.Height!=h){
            if(sample!=null)sample.Dispose();
            sample=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        }
        using(Graphics g=Graphics.FromImage(sample)){
            IntPtr dc=g.GetHdc(),screen=GetDC(IntPtr.Zero);
            try{
                SetStretchBltMode(dc,4);
                ready=StretchBlt(dc,0,0,w,h,screen,Left,Top,Width,Height,0x40CC0020);
            } finally {ReleaseDC(IntPtr.Zero,screen);g.ReleaseHdc(dc);}
        }
        Invalidate();
    }
    void Glass() {
        int corner=2;
        DwmSetWindowAttribute(Handle,33,ref corner,4);
        refresh.Stop();
        ready=false;
        SetWindowDisplayAffinity(Handle,0); if(Visible && shade!=3 && SetWindowDisplayAffinity(Handle,17u)){
            refresh.Start();SampleFrame();
        }
        foreach(ToolStripMenuItem item in style.DropDownItems)item.Checked=(int)item.Tag==shade;
        Invalidate();
    } 
    readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SubtitleMask","bounds.txt");
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval=800 };
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    readonly System.Windows.Forms.Timer peek = new System.Windows.Forms.Timer { Interval=16 };
    ToolStripMenuItem toggle;
    Rectangle original;
    Point start;
    int edges;
    bool dragging,hover,registered;
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get { var p=base.CreateParams; p.ExStyle |= 0x08000080; return p; }
    }
    void CenterMask() {
        Rectangle r=Screen.FromPoint(Cursor.Position).Bounds;
        Bounds=new Rectangle(r.Left+r.Width/8,r.Top+r.Height*81/100,r.Width*3/4,r.Height/9);
    }
    void LoadBounds() {
        CenterMask();
        try {
            int[] b=Array.ConvertAll(File.ReadAllLines(file),int.Parse);
            if(b.Length>4 && b[4]>=0 && b[4]<=3)shade=b[4];
            Rectangle r=new Rectangle(b[0],b[1],b[2],b[3]);
            foreach(Screen s in Screen.AllScreens)
                if(s.Bounds.Contains(r) && r.Width>=100 && r.Height>=20) { Bounds=r; break; }
        } catch(Exception) { }
    }
    void SaveBounds() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllLines(file,Array.ConvertAll(new int[]{Left,Top,Width,Height,shade},v=>v.ToString()));
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    void RaiseMask() {
        if(Visible && !menu.Visible && !dragging) SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x13);
    }
    void Display(bool on) {
        peek.Stop();
        hover=false;
        if(!on)SetWindowDisplayAffinity(Handle,0); Visible=on;
        toggle.Text=on ? "隐藏遮挡条" : "显示遮挡条";
        if(on) { RaiseMask(); Glass(); }
    }
    Mask() {
        Text="字幕遮挡条";
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;
        BackColor=Color.Black;
        DoubleBuffered=true;
        MinimumSize=new Size(100,20);
        TopMost=true;
        LoadBounds();
        toggle=new ToolStripMenuItem("隐藏遮挡条",null,(s,e)=>Display(!Visible));
        menu.Items.Add(toggle);
        foreach(string label in new[]{"轻透毛玻璃","柔和毛玻璃","深色毛玻璃","纯黑"}){
            var option=new ToolStripMenuItem(label){Tag=style.DropDownItems.Count};
            option.Click+=(s,e)=>{shade=(int)((ToolStripMenuItem)s).Tag;Glass();SaveBounds();};
            style.DropDownItems.Add(option);
        }
        menu.Items.Add(style);
        refresh.Tick+=(s,e)=>SampleFrame(); VisibleChanged+=(s,e)=>{if(!Visible)refresh.Stop();};
        menu.Items.Add(new ToolStripMenuItem("在遮挡条上按住中键查看原文"){Enabled=false});
        menu.Items.Add("重置位置并恢复毛玻璃",null,(s,e)=>{CenterMask();if(shade==3)shade=1;Display(true);SaveBounds();});
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出",null,(s,e)=>Close());
        ContextMenuStrip=menu;
        tray.Icon=SystemIcons.Application;
        tray.ContextMenuStrip=menu;
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Display(!Visible);};
        // Hiding the window releases mouse capture, so check the button until release.
        peek.Tick+=(s,e)=>{if((GetAsyncKeyState(4) & 0x8000)==0)Display(true);};
        tick.Tick+=(s,e)=>{RaiseMask();if(Visible && shade!=3 && (!refresh.Enabled || !ready))Glass();};
        Shown+=(s,e)=>{
            Glass();
            registered=RegisterHotKey(Handle,1,0x4003,(uint)Keys.S);
            toggle.ShortcutKeyDisplayString=registered?"Ctrl+Alt+S":"快捷键被占用";
            tray.Text="字幕遮挡条 · 左键显隐 · 右键菜单";
            tray.Visible=true;
            tray.ShowBalloonTip(5000,"字幕遮挡条","按住鼠标中键查看原文，松开恢复遮挡。\n"+(registered?"Ctrl+Alt+S 显示或隐藏":"快捷键不可用，请单击托盘图标切换。"),ToolTipIcon.Info);
            tick.Start();
        };
        FormClosed+=(s,e)=>{
            refresh.Dispose();if(sample!=null)sample.Dispose();tick.Dispose(); peek.Dispose();
            if(registered) UnregisterHotKey(Handle,1);
            tray.Visible=false;tray.Dispose();menu.Dispose();SaveBounds();
        };
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x312 && m.WParam.ToInt32()==1) {Display(!Visible);return;}
        base.WndProc(ref m);
    }
    int Hit(Point p) {
        int n=Math.Min(9,Height/4);
        return (p.X<9?1:p.X>=Width-9?2:0) | (p.Y<n?4:p.Y>=Height-n?8:0);
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e);
        if(e.Button==MouseButtons.Middle && !dragging){
            Display(false);
            peek.Start();
            return;
        }
        if(e.Button!=MouseButtons.Left)return;
        edges=Hit(e.Location);start=Cursor.Position;original=Bounds;dragging=true;Capture=true;
    }
    protected override void OnMouseCaptureChanged(EventArgs e) {
        base.OnMouseCaptureChanged(e);
        if(!Capture && dragging){dragging=false; SaveBounds();Invalidate();}
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        base.OnMouseUp(e);
        if(e.Button==MouseButtons.Left && dragging){dragging=false;Capture=false;SaveBounds();Invalidate();}
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        if(!dragging){
            int h=Hit(e.Location);
            Cursor=h==0?Cursors.SizeAll:h<3?Cursors.SizeWE:h==4||h==8?Cursors.SizeNS:h==5||h==10?Cursors.SizeNWSE:Cursors.SizeNESW;
            if(!hover){hover=true;Invalidate();}
            return;
        }
        Point p=Cursor.Position;
        int dx=p.X-start.X,dy=p.Y-start.Y;
        Rectangle r=original;
        if(edges==0)r.Offset(dx,dy);
        else {
            int l=r.Left,t=r.Top,b=r.Bottom,a=r.Right;
            if((edges&1)!=0)l=Math.Min(a-100,l+dx);
            if((edges&2)!=0)a=Math.Max(l+100,a+dx);
            if((edges&4)!=0)t=Math.Min(b-20,t+dy);
            if((edges&8)!=0)b=Math.Max(t+20,b+dy);
            r=Rectangle.FromLTRB(l,t,a,b);
        }
        Bounds=r;
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        if(ready && sample!=null && shade!=3){
            var g=e.Graphics;
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
            using(var attr=new System.Drawing.Imaging.ImageAttributes()){
                attr.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                g.DrawImage(sample,ClientRectangle,0,0,sample.Width,sample.Height,GraphicsUnit.Pixel,attr);
            }
            using(var tint=new SolidBrush(Color.FromArgb(new int[]{25,58,108}[shade],24,28,34)))
                g.FillRectangle(tint,ClientRectangle);
        }
        if(!hover)return;
        e.Graphics.DrawRectangle(Pens.SlateGray,0,0,Width-1,Height-1);
        string hint=Width<170?"按住中键":Width<600?"按住中键查看原文":"按住中键查看原文    ·    拖动移动    ·    拉边缘缩放    ·    右键菜单"+(registered?"    ·    Ctrl+Alt+S 显隐":"");
        TextRenderer.DrawText(e.Graphics,hint,SystemFonts.MessageBoxFont,ClientRectangle,Color.Silver,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
    [STAThread] static void Main() {
        bool first;
        using(var mutex=new Mutex(true,"Local\\EnglishSubtitleMask_v1",out first)){
            if(!first){MessageBox.Show("字幕遮挡条已运行。单击任务栏托盘图标可切换显隐，右键可重置位置。","字幕遮挡条");return;}
            SetProcessDPIAware();Application.EnableVisualStyles();Application.Run(new Mask());
        }
    }
}





