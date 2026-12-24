// Interactive opt-in smoke test. Only samples its temporary swatch. No file or clipboard output.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace QingJie {
internal sealed class TestSwatch:Form {
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams {get{CreateParams p=base.CreateParams;p.ExStyle|=0x08000000;return p;}}
    internal TestSwatch(){
        TopMost=true;ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;BackColor=Color.FromArgb(15,133,104);
        Rectangle panel=Screen.PrimaryScreen.WorkingArea;
        Bounds=new Rectangle(panel.Left+29,panel.Bottom-115,180,78);
    }
    protected override void OnPaint(PaintEventArgs e){
        Art.Label(e.Graphics,"轻截 · 取样测试",new Rectangle(0,0,Width,50),15,Color.White,true);
        e.Graphics.FillRectangle(Brushes.Gold,93,54,35,13);
    }
    internal void Verify(){
        Rectangle view=SystemInformation.VirtualScreen;
        Rectangle self=Bounds;self.Offset(-view.X,-view.Y);
        bool match=Native.Windows(view).Exists(r=>Math.Abs(r.X-self.X)<4&&Math.Abs(r.Y-self.Y)<4&&Math.Abs(r.Width-self.Width)<4);
        if(!match)throw new Exception("The synthetic test window was not recognized");
        Console.WriteLine("Window detection OK");
        Rectangle region=new Rectangle(Left+42,Top+56,82,9);
        for(int x=region.Left;x<region.Right;x++)for(int y=region.Top;y<region.Bottom;y++)
            if(WindowFromPoint(new Point(x,y))!=Handle)throw new InvalidOperationException("Test area is covered");
        using(Bitmap pic=Native.Grab(region)){
            if(pic.GetPixel(4,4).ToArgb()!=BackColor.ToArgb()||pic.GetPixel(64,4).ToArgb()!=Color.Gold.ToArgb())
                throw new Exception("Unexpected colors");
            Console.WriteLine("Native 82 x 9 pixel capture and color check OK");
        }
    }
}
internal class DesktopSmoke {
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==1&&args[0]=="--scroll")return ScrollSmoke.Run();
        int exit=1;
        using(TestSwatch swatch=new TestSwatch())using(Timer timer=new Timer{Interval=330}){
            timer.Tick+=delegate{
                timer.Stop();
                try{
                    swatch.Verify();
                    using(Home home=new Home()){
                        bool registered=home.SetShortcut(Keys.Control|Keys.Alt|Keys.X);
                        Console.WriteLine("Ctrl Alt X available on desktop: "+registered);
                        if(registered&&!home.SetShortcut(Keys.None))throw new InvalidOperationException("Hotkey release failed");
                    }
                    exit=0;
                }catch(Exception ex){Console.WriteLine(ex.Message);}
                finally{swatch.Close();}
            };
            timer.Start();Application.Run(swatch);
        }
        return exit;
    }
}
}
