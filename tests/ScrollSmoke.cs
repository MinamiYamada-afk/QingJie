// Opt-in interactive test. Only uses a self-drawn window, no output files, clipboard or synthetic desktop input.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Forms;

namespace QingJie {
internal partial class Editor {
    internal void StartScrollCheck(Rectangle area){
        chosen=true;box=area;toolOrigin=area.Location;
        BeginScroll();scrollTimer.Stop();
        if(!scrolling)throw new Exception("Cannot start scroll capture");
    }
    internal void CheckScrollView(ScrollSmoke page,int offset){
        if(preview.IsEmpty||!scrollLayout.Track.Contains(preview)||preview.IntersectsWith(tools))
            throw new Exception("Missing or obscured scroll preview");
        for(int y=box.Top;y<box.Bottom;y+=10)for(int x=box.Left;x<box.Right;x+=10){
            Point p=new Point(x,y);
            IntPtr expected=Region.IsVisible(p)?Handle:page.Handle;
            if(Native.WindowFromPoint(PointToScreen(p))!=expected)
                throw new Exception("Test swatch is covered, skipped the sample");
        }
        if(Native.WindowFromPoint(PointToScreen(new Point(box.Left+box.Width/2,box.Top+box.Height/2)))!=page.Handle)
            throw new Exception("The document cannot receive mouse input");
        QueueScroll();
        var job=pendingScroll;
        QueueScroll();
        if(job==null||job!=pendingScroll)throw new Exception("Unexpected overlapping workers");
        if(offset==266)DrainScroll(true);
        else{
            var watch=System.Diagnostics.Stopwatch.StartNew();
            while(pendingScroll!=null&&watch.ElapsedMilliseconds<3000){Application.DoEvents();Thread.Sleep(2);}
        }
        if(pendingScroll!=null||capturedSize!=stitch.Size)throw new Exception("Preview did not catch up");
        if(scrollError!=null||stitch.Position!=offset)
            throw new Exception("Failed to align at "+offset+" ("+scrollError+", got "+stitch.Position+")");
        if(stitch.Image.Height!=box.Height+offset)throw new Exception("Unexpected output length");
        for(int y=0;y<stitch.Image.Height;y+=3)for(int x=0;x<box.Width;x+=3)
            if(stitch.Image.GetPixel(x,y)!=page.Content.GetPixel(box.X+x,box.Y+y))
                throw new Exception("Unexpected pixels at "+x+", "+y);
        Console.WriteLine("Native scroll capture OK at "+offset+", controls overlapping selection: "+scrollLayout.Overlap);
    }
}
internal sealed class ScrollSmoke : Form {
    internal readonly Bitmap Content;
    int offset;
    protected override bool ShowWithoutActivation{get{return true;}}
    ScrollSmoke(){
        AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;
        Rectangle screen=Screen.PrimaryScreen.WorkingArea;
        Bounds=new Rectangle(screen.Left+18,screen.Top+18,Math.Min(780,screen.Width-36),Math.Min(470,screen.Height-36));
        DoubleBuffered=true;
        Content=new Bitmap(Width,Height+310,PixelFormat.Format32bppRgb);
        using(Graphics g=Graphics.FromImage(Content)){
            g.Clear(Color.White);Art.Quality(g);
            Random random=new Random(332);
            for(int y=0;y<Content.Height;y+=37){
                using(Brush ink=new SolidBrush(Color.FromArgb(27,random.Next(100,200),random.Next(60,150))))
                    g.FillRectangle(ink,100,y+3,random.Next(50,270),22);
                Art.Label(g,"轻截  ·  滚动测试 "+y,new Rectangle(368,y+2,230,28),14,Art.Ink);
            }
        }
    }
    protected override void OnPaint(PaintEventArgs e){e.Graphics.DrawImageUnscaled(Content,0,-offset);}
    protected override void Dispose(bool disposing){if(disposing)Content.Dispose();base.Dispose(disposing);}
    static void PaintWindows(){
        Application.DoEvents();Thread.Sleep(100);Application.DoEvents();
    }
    void TryCapture(Rectangle area,bool topBar=false){
        offset=0;Refresh();PaintWindows();
        using(Editor ed=new Editor(Images.Copy(Content,ClientRectangle),Bounds,new List<Rectangle>())){
            if(topBar)area=Rectangle.FromLTRB(10,ed.D(65),Width-10,Height-8);
            ed.Show();ed.StartScrollCheck(area);PaintWindows();
            foreach(int y in new[]{0,89,177,266}){
                offset=y;Refresh();PaintWindows();
                ed.CheckScrollView(this,offset);
            }
            ed.Do(Tool.Cancel);
        }
    }
    internal static int Run(){
        try{
            using(ScrollSmoke page=new ScrollSmoke()){
                page.Show();Native.Round(page.Handle,false);
                page.TryCapture(new Rectangle(50,80,458,275));
                page.TryCapture(page.ClientRectangle);
                page.TryCapture(page.ClientRectangle,true);
            }
            return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
}
