using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace QingJie {
internal sealed class ScrollRows {
    const int Samples=68;
    internal readonly int H;
    readonly byte[] lum;
    readonly int[] busy;
    internal ScrollRows(Bitmap b){
        H=b.Height;lum=new byte[Samples*H];busy=new int[H];
        // Avoid allocating a full desktop-sized byte array on each tick.
        byte[] bytes=new byte[b.Width*4];
        BitmapData data=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            for(int y=0;y<H;y++) {
                Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),bytes,0,bytes.Length);
                int level=0;
                for(int x=0;x<Samples;x++){
                    int px=4*(4+(b.Width-16)*x/Samples);
                    int v=(bytes[px]+bytes[px+1]*2+bytes[px+2])>>2;
                    lum[y*Samples+x]=(byte)v;
                    if(x>0)busy[y]+=Math.Min(48,Math.Abs(level-v));
                    level=v;
                }
            }
        }finally{b.UnlockBits(data);}
    }
    int Distance(int a,ScrollRows next,int b,int limit){
        int d=0;
        int m=a*Samples,n=b*Samples;
        for(int x=0;x<Samples&&d<limit;x++)d+=Math.Min(38,Math.Abs(lum[m+x]-next.lum[n+x]));
        return d;
    }
    // Positive offsets mean the document moved up. Reject matches made only of blank rows.
    internal int Offset(ScrollRows next){
        if(next.H!=H)return int.MinValue;
        int first=H,last=0,changes=0,unchanged=0,detail=0;
        for(int y=0;y<H;y++){
            bool changed=Distance(y,next,y,Samples+1)>Samples;
            if(busy[y]>100){detail++;if(!changed)unchanged++;}
            if(changed){
                first=Math.Min(first,y);last=y;changes++;
            }
        }
        if(changes<Math.Max(3,H/170))return 0;
        // A hovered link or a blinking caret is not a scroll.
        if(changes<H/6&&unchanged>detail*.78)return 0;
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
                int tolerance=Math.Min(Samples*4,24+energy/5);
                int dist=Distance(index,next,y,tolerance);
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
    internal int ViewTop {get{return Position-lowest;}}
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
}
