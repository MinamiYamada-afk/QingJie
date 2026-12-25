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
[assembly: AssemblyVersion("1.4.8.0")]

namespace QingJie {
internal static class Native {
    [DllImport("user32.dll",SetLastError=true)] internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
    [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp, IntPtr lp);
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern bool IsWindowEnabled(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern bool SetWindowDisplayAffinity(IntPtr hwnd,uint affinity);
    [DllImport("user32.dll")] internal static extern bool GetWindowDisplayAffinity(IntPtr hwnd,out uint affinity);
    [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr window,int message,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point,uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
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
    internal const int DpiChanged=0x02E0;
    internal static Rectangle SuggestedBounds(IntPtr ptr){
        if(ptr==IntPtr.Zero)return Rectangle.Empty;
        Box b=(Box)Marshal.PtrToStructure(ptr,typeof(Box));
        return Rectangle.FromLTRB(b.L,b.T,b.R,b.B);
    }
    internal static uint MonitorDpi(Point point){
        uint x,y;
        try{return GetDpiForMonitor(MonitorFromPoint(point,2),0,out x,out y)==0?x:0;}
        catch(DllNotFoundException){return 0;}
        catch(EntryPointNotFoundException){return 0;}
    }
    internal static void Round(IntPtr h,bool enabled) {
        try { int value=enabled?2:1; DwmSetWindowAttribute(h,33,ref value,4); } catch {}
    }
    internal static void Drag(Control c) {ReleaseCapture();SendMessage(c.Handle,0xA1,(IntPtr)2,IntPtr.Zero);}
    // WinForms drops capture after dispatching MouseUp, even when our event handler ignores it.
    internal static bool OtherButtonUp(int message,MouseButtons dragButton){
        if(dragButton==MouseButtons.None)return false;
        switch(message){
        case 0x202:return dragButton!=MouseButtons.Left;
        case 0x205:return dragButton!=MouseButtons.Right;
        case 0x208:return dragButton!=MouseButtons.Middle;
        case 0x20C:return true; // X buttons never start a drag
        default:return false;
        }
    }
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
    internal static readonly Icon AppIcon=Art.BrandIcon(SystemInformation.IconSize.Width);
    internal static string DataDir { get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QingJie");} }
    internal static string Stamp {get {return "轻截_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");}}
    internal static Bitmap Copy(Image src, Rectangle r) {
        if(r.Width<1||r.Height<1||r.Width>32000||r.Height>32000||(long)r.Width*r.Height>65000000)
            throw new InvalidOperationException("图片尺寸过大，请缩小范围后重试。");
        return Draw(src,r,r.Size,false);
    }
    internal static Bitmap Copy(Image src) {return Copy(src,new Rectangle(Point.Empty,src.Size));}
    internal static Bitmap Resize(Image src,int w,int h) {
        return Draw(src,new Rectangle(Point.Empty,src.Size),new Size(w,h),true);
    }
    static Bitmap Draw(Image src,Rectangle source,Size size,bool resize){
        Bitmap result=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppRgb);
        try{
            using(Graphics g=Graphics.FromImage(result)){
                g.Clear(Color.White);
                if(resize){
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                }
                g.DrawImage(src,new Rectangle(Point.Empty,size),source,GraphicsUnit.Pixel);
            }
            return result;
        }catch{result.Dispose();throw;}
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
}
internal static class Program {
    internal static void Resolve() {
        AppDomain.CurrentDomain.AssemblyResolve+=delegate(object sender,ResolveEventArgs a) {
            string library=new AssemblyName(a.Name).Name;
            if(library!="zxing"&&library!="Microsoft.Web.WebView2.Core")return null;
            using(Stream res=Assembly.GetExecutingAssembly().GetManifestResourceStream(library+".dll")){
                if(res==null)return null;
                using(MemoryStream m=new MemoryStream()){res.CopyTo(m);return Assembly.Load(m.ToArray());}
            }
        };
    }
    [STAThread] static void Main(string[] args) {
        try{Run(args);}
        finally{Art.DisposeBrandIcons();}
    }
    static void Run(string[] args){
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
                RunWithActivation(app,show,app.ShowHome);
            }
        }
    }
    internal static void RunWithActivation(Form app,WaitHandle show,Action activate){
        RegisteredWaitHandle wait=null;
        // AutoReset retains an early signal until the handle exists and --tray has hidden the form.
        app.Shown+=delegate{
            wait=ThreadPool.RegisterWaitForSingleObject(show,delegate{
                try{app.BeginInvoke(activate);}
                catch(InvalidOperationException){} // The window closed while a callback was queued.
            },null,-1,false);
        };
        try{Application.Run(app);}
        finally{if(wait!=null)wait.Unregister(null);}
    }
}
}
