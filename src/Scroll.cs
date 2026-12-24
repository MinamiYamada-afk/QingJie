using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace QingJie {
internal sealed class ScrollRows {
    const int Samples=68;
    internal readonly int H;
    readonly byte[] lum;
    readonly int[] busy;
    internal ScrollRows(Bitmap b){
        H=b.Height;lum=new byte[Samples*H];busy=new int[H];
        byte[] bytes=Recognition.Pixels(b);
        for(int y=0;y<H;y++) {
            int level=0;
            for(int x=0;x<Samples;x++){
                int px=4*(b.Width*y+4+(b.Width-16)*x/Samples);
                int v=(bytes[px]*2+bytes[px+1]*4+bytes[px+2]*2)>>3;
                lum[y*Samples+x]=(byte)v;
                if(x>0)busy[y]+=Math.Min(48,Math.Abs(level-v));
                level=v;
            }
        }
    }
    int Distance(int a,ScrollRows next,int b){
        int d=0;
        int m=a*Samples,n=b*Samples;
        for(int x=0;x<Samples;x++)d+=Math.Min(38,Math.Abs(lum[m+x]-next.lum[n+x]));
        return d;
    }
    // Positive offsets mean the document moved up. Reject matches made only of blank rows.
    internal int Offset(ScrollRows next){
        if(next.H!=H)return int.MinValue;
        int first=H,last=0,changes=0;
        for(int y=0;y<H;y++){
            if(Distance(y,next,y)>Samples){
                first=Math.Min(first,y);last=y;changes++;
            }
        }
        if(changes<Math.Max(3,H/170))return 0;
        int top=0,bottom=H;
        for(int y=0;y<first;y++)if(busy[y]>120)top=y+1;
        for(int y=H-1;y>last;y--)if(busy[y]>120)bottom=y;
        int height=bottom-top;
        int stride=Math.Max(1,height/170),best=0;
        double bestScore=0,runner=0;
        int maxShift=Math.Min(height-26,(int)(height*.86));
        for(int d=-maxShift;d<=maxShift;d++) {
            if(d==0)continue;
            int from=top+Math.Max(0,-d)+1,to=bottom-Math.Max(0,d)-1;
            double matches=0;int interesting=0;
            for(int y=from;y<to;y+=stride) {
                int index=y+d;
                int energy=Math.Max(busy[index],next.busy[y]);
                if(energy<45)continue;
                int dist=Distance(index,next,y);
                int tolerance=Math.Min(Samples*4,24+energy/5);
                if(dist<tolerance) matches+=1.0-.75*dist/tolerance;
                interesting++;
            }
            if(interesting<4)continue;
            double score=matches/interesting*Math.Min(1,interesting/11.0);
            if(score>bestScore){
                if(Math.Abs(d-best)>2)runner=bestScore;
                bestScore=score;best=d;
            }else if(Math.Abs(d-best)>2&&score>runner)runner=score;
        }
        if(bestScore<.60||bestScore-runner<.012)return int.MinValue;
        return best;
    }
}
internal sealed class Stitcher : IDisposable {
    internal Bitmap Image;
    internal int Position;
    ScrollRows last;
    int lowest,highest;
    int height;
    internal Stitcher(Bitmap first){
        Image=Images.Copy(first);last=new ScrollRows(first);height=first.Height;
    }
    internal int Add(Bitmap frame){
        if(frame.Width!=Image.Width||frame.Height!=height)return int.MinValue;
        ScrollRows next=new ScrollRows(frame);
        int dy=last.Offset(next);
        if(dy==0||dy==int.MinValue)return dy;
        int to=Position+dy;
        int up=Math.Max(0,lowest-to),down=Math.Max(0,to-highest);
        if(up+down>0) {
            int newHeight=Image.Height+up+down;
            if(newHeight>30000||(long)newHeight*frame.Width>42000000)throw new InvalidOperationException("已达长度上限，请完成截图");
            Bitmap combined=new Bitmap(frame.Width,newHeight,PixelFormat.Format32bppRgb);
            using(Graphics g=Graphics.FromImage(combined)){
                // Place the seam inside the overlap, keeping fixed headers and footers once.
                int cut=up>0?(height+up)/2:newHeight-(height+down)/2;
                if(up>0) {
                    CopyStrip(g,frame,0,0,cut);
                    CopyStrip(g,Image,cut-up,cut,newHeight-cut);
                }else{
                    CopyStrip(g,Image,0,0,cut);
                    CopyStrip(g,frame,cut-(newHeight-height),cut,newHeight-cut);
                }
            }
            Image.Dispose();Image=combined;lowest-=up;highest+=down;
        }
        last=next;Position=to;
        return dy;
    }
    static void CopyStrip(Graphics g,Bitmap img,int y,int target,int h){
        if(h>0)g.DrawImage(img,new Rectangle(0,target,img.Width,h),new Rectangle(0,y,img.Width,h),GraphicsUnit.Pixel);
    }
    public void Dispose(){if(Image!=null)Image.Dispose();}
}
internal sealed class ScrollPanel : PanelForm {
    readonly Rectangle area;
    readonly Timer frames=new Timer{Interval=220};
    readonly Timer start=new Timer{Interval=300};
    Stitcher stitch;
    string state="正在准备，请稍候";
    bool bad;
    internal Bitmap Result;
    ActionButton finish;
    internal ScrollPanel(Rectangle area):base("滚动截图",236,324,true) {
        this.area=area;
        ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
        Rectangle mon=Screen.FromRectangle(area).WorkingArea;
        int x=area.Right+D(12);
        if(x+Width>mon.Right)x=area.Left-D(12)-Width;
        if(x<mon.Left)x=mon.Right-Width-D(8);
        int y=Art.Clamp(area.Top,mon.Top+D(8),mon.Bottom-Height-D(8));
        if(area.Bottom+D(12)+Height<mon.Bottom&&new Rectangle(x,y,Width,Height).IntersectsWith(area))y=area.Bottom+D(12);
        else if(area.Top-D(12)-Height>mon.Top&&new Rectangle(x,y,Width,Height).IntersectsWith(area))y=area.Top-D(12)-Height;
        Location=new Point(x,y);
        Add(Tool.Cancel,"取消",R(14,269,86,40),Close);
        finish=Add(Tool.Ok,"完成并编辑",R(106,269,116,40),Complete);
        finish.Primary=true;finish.Enabled=false;
        frames.Tick+=delegate{Sample();};
        start.Tick+=delegate{start.Stop();Sample();if(stitch!=null&&!bad)frames.Start();};
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override void OnShown(EventArgs e){
        base.OnShown(e);bool excluded=Native.SetWindowDisplayAffinity(Handle,0x11);
        if(!excluded&&Bounds.IntersectsWith(area)){state="请缩小选区，留出预览位置";bad=true;Invalidate();return;}
        start.Start();
    }
    void Sample(){
        try{
            using(Bitmap b=Native.Grab(area)) {
                if(stitch==null){
                    stitch=new Stitcher(b);finish.Enabled=true;bad=false;state="在原页面缓慢滚动鼠标";
                }else{
                    int moved=stitch.Add(b);
                    if(moved==0&&!bad)return;
                    bad=moved==int.MinValue;
                    state=bad?"未对齐，请往回滚动一点":moved==0?"已回到上次拼接位置":"已拼接，继续滚动或完成";
                }
            }
        }catch(Exception ex){frames.Stop();bad=true;state=ex.Message;}
        Invalidate();
    }
    void Complete(){
        if(stitch==null)return;frames.Stop();
        if(!bad)Sample();
        if(bad&&MessageBox.Show(this,"最近的画面未拼入。要保留预览中已拼好的部分吗？","滚动截图",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK){
            frames.Start();return;
        }
        Result=stitch.Image;stitch.Image=null;Close();
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k) {
        if(k==Keys.Escape){Close();return true;}if(k==Keys.Enter){Complete();return true;}return base.ProcessCmdKey(ref m,k);
    }
    protected override void OnPaint(PaintEventArgs e){
        Graphics g=e.Graphics;Art.Quality(g);
        Art.Stroke(g,new Rectangle(0,0,Width-1,Height-1),D(8),Art.Border);
        Art.Icon(g,Tool.Long,R(15,16,21,21),Art.Accent);Caption(g,"滚动截图",R(43,10,149,32),15,true);
        Caption(g,state,R(16,42,210,28),13,false,bad?Art.Red:Art.Muted);
        Rectangle r=R(14,78,208,146);Art.Fill(g,r,D(6),Art.Surface);
        if(stitch!=null&&stitch.Image!=null){
            Bitmap b=stitch.Image;float z=Math.Min((r.Width-6f)/b.Width,(r.Height-6f)/b.Height);
            int w=Math.Max(1,(int)(b.Width*z)),h=Math.Max(1,(int)(b.Height*z));
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            g.DrawImage(b,new Rectangle(r.Left+(r.Width-w)/2,r.Top+(r.Height-h)/2,w,h),new Rectangle(Point.Empty,b.Size),GraphicsUnit.Pixel);
            Art.Label(g,b.Width+" × "+b.Height+" px",R(12,228,212,29),D(13),Art.Accent,true);
        }
    }
    protected override void Dispose(bool disposing){if(disposing){frames.Dispose();start.Dispose();if(stitch!=null)stitch.Dispose();}base.Dispose(disposing);}
}
}
