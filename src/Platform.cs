using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("轻截")]
[assembly: AssemblyProduct("轻截")]
[assembly: AssemblyDescription("独立截图与标注工具")]
[assembly: AssemblyVersion("1.2.0.0")]

namespace QingJie {
internal static class Native {
    [DllImport("user32.dll",SetLastError=true)] internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
    [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern bool SetWindowDisplayAffinity(IntPtr hwnd,uint affinity);
    [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out Box rect,int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out int val,int size);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int val,int size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Box rect);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc,IntPtr lp);
    delegate bool EnumProc(IntPtr handle,IntPtr lp);
    [StructLayout(LayoutKind.Sequential)] struct Box { public int L,T,R,B; }
    internal static void Round(IntPtr h,bool enabled) {
        try { int value=enabled?2:1; DwmSetWindowAttribute(h,33,ref value,4); } catch {}
    }
    internal static void Drag(Control c) {ReleaseCapture();SendMessage(c.Handle,0xA1,(IntPtr)2,IntPtr.Zero);}
    internal static List<Rectangle> Windows(Rectangle area) {
        List<Rectangle> result=new List<Rectangle>();
        IntPtr shell=GetShellWindow();
        EnumWindows(delegate(IntPtr handle,IntPtr lp) {
            if(handle==shell || !IsWindowVisible(handle) || IsIconic(handle))return true;
            Box r;int cloaked;
            if(DwmGetWindowAttribute(handle,14,out cloaked,4)==0 && cloaked!=0)return true;
            if(DwmGetWindowAttribute(handle,9,out r,16)!=0 && !GetWindowRect(handle,out r))return true;
            Rectangle rect=Rectangle.Intersect(area, Rectangle.FromLTRB(r.L,r.T,r.R,r.B));
            if(rect.Width>=24&&rect.Height>=18&&rect!=area) {
                rect.Offset(-area.X,-area.Y);result.Add(rect);
            }
            return true;
        },IntPtr.Zero);
        return result;
    }
    internal static Bitmap Grab(Rectangle area) {
        Bitmap b=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb);
        try {
            using(Graphics g=Graphics.FromImage(b)) g.CopyFromScreen(area.Location,Point.Empty,area.Size,CopyPixelOperation.SourceCopy);
            return b;
        } catch {b.Dispose();throw;}
    }
}
internal static class Images {
    internal static Icon AppIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    internal static string DataDir { get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QingJie");} }
    internal static string Favorites {get {return Path.Combine(DataDir,"收藏");}}
    internal static string Stamp {get {return "轻截_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");}}
    internal static Bitmap Copy(Image src, Rectangle r) {
        if(r.Width<1||r.Height<1||r.Width>32000||r.Height>32000||(long)r.Width*r.Height>65000000)
            throw new InvalidOperationException("图片尺寸过大，请缩小范围后重试。");
        Bitmap result=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppRgb);
        using(Graphics g=Graphics.FromImage(result)) {
            g.Clear(Color.White);
            g.DrawImage(src,new Rectangle(0,0,r.Width,r.Height),r,GraphicsUnit.Pixel);
        }
        return result;
    }
    internal static Bitmap Copy(Image src) {return Copy(src,new Rectangle(Point.Empty,src.Size));}
    internal static Bitmap Resize(Image src,int w,int h) {
        Bitmap b=new Bitmap(w,h,PixelFormat.Format32bppRgb);
        using(Graphics g=Graphics.FromImage(b)) {
            g.Clear(Color.White); g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(src,new Rectangle(0,0,w,h),new Rectangle(Point.Empty,src.Size),GraphicsUnit.Pixel);
        }
        return b;
    }
    internal static bool Save(IWin32Window owner,Bitmap bitmap) {
        using(SaveFileDialog dialog=new SaveFileDialog()) {
            dialog.Filter="PNG 图片|*.png|JPEG 图片|*.jpg;*.jpeg|BMP 位图|*.bmp";
            dialog.FileName=Stamp;dialog.DefaultExt="png";dialog.AddExtension=true;dialog.RestoreDirectory=true;
            if(dialog.ShowDialog(owner)!=DialogResult.OK)return false;
            string ext=Path.GetExtension(dialog.FileName).ToLowerInvariant();
            bitmap.Save(dialog.FileName,ext==".bmp"?ImageFormat.Bmp:ext==".jpg"||ext==".jpeg"?ImageFormat.Jpeg:ImageFormat.Png);
            return true;
        }
    }
    internal static void Favorite(Bitmap img) {
        Directory.CreateDirectory(Favorites);img.Save(Path.Combine(Favorites, Stamp+".png"), ImageFormat.Png);
    }
    internal static void OpenFavorites() {Directory.CreateDirectory(Favorites);Process.Start(new ProcessStartInfo(Favorites){UseShellExecute=true});}
    internal static DataObject ImageData(Bitmap flat,MemoryStream png){
        png.Position=0;
        DataObject obj=new DataObject();obj.SetImage(flat);obj.SetData("PNG",false,png);return obj;
    }
    internal static void Clip(Bitmap b) {
        // Opaque DIB keeps dark and light clipboard consumers consistent.
        using(Bitmap flat=b.Clone(new Rectangle(Point.Empty,b.Size),PixelFormat.Format24bppRgb))
        using(MemoryStream png=new MemoryStream()) {
            b.Save(png,ImageFormat.Png);
            Clipboard.SetDataObject(ImageData(flat,png),true,10,55);
        }
    }
    internal static void ClipText(string s) {if(!string.IsNullOrEmpty(s)) Clipboard.SetDataObject(s,true,10,50);}
    internal static void Error(IWin32Window owner,Exception e) {
        MessageBox.Show(owner,e.GetBaseException().Message,"轻截",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    internal static void Add(ContextMenuStrip menu,string label,Action action,bool enabled=true) {
        ToolStripMenuItem item=new ToolStripMenuItem(label);item.Enabled=enabled;
        item.Click+=delegate {try{action();}catch(Exception e){Error(menu.SourceControl,e);}}; menu.Items.Add(item);
    }
    internal static ContextMenuStrip Menu() {
        ContextMenuStrip m=new ContextMenuStrip {ShowImageMargin=false,Font=Art.Font(14*Art.Scale()),Padding=new Padding(5,6,5,6),BackColor=Color.White,ForeColor=Art.Ink};
        m.RenderMode=ToolStripRenderMode.System;return m;
    }
}
internal static class Program {
    internal static void Resolve() {
        AppDomain.CurrentDomain.AssemblyResolve+=delegate(object sender,ResolveEventArgs a) {
            string library=new AssemblyName(a.Name).Name;
            if(library!="zxing"&&library!="Microsoft.Web.WebView2.Core")return null;
            using(Stream res=Assembly.GetExecutingAssembly().GetManifestResourceStream(library+".dll"))
            using(MemoryStream m=new MemoryStream()) {res.CopyTo(m);return Assembly.Load(m.ToArray());}
        };
    }
    [STAThread] static void Main(string[] args) {
        Resolve();
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException+=delegate(object sender,ThreadExceptionEventArgs a){Images.Error(Form.ActiveForm,a.Exception);};
        if(args.Length==1 && args[0]=="--self-test") {
            try {Environment.ExitCode=Recognition.SelfTest()?0:1;}catch{Environment.ExitCode=2;}return;
        }
        bool first;
        using(EventWaitHandle show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\QingJie.Home.893180A7",out first)) {
            if(!first) {show.Set();return;}
            using(Home app=new Home()) {
                if(args.Length==1&&args[0]=="--tray"){
                    app.Opacity=0;
                    app.Shown+=delegate{app.Hide();app.Opacity=1;};
                }
                RegisteredWaitHandle wait=ThreadPool.RegisterWaitForSingleObject(show,delegate {
                    try{app.BeginInvoke(new Action(app.ShowHome));}catch(InvalidOperationException){}
                },null,-1,false);
                Application.Run(app);wait.Unregister(null);
            }
        }
    }
}
}
