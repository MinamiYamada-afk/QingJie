using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace QingJie {
internal sealed class ScrollRows {
    const int Samples=68,Bands=8;
    internal readonly int H;
    readonly byte[] lum;
    readonly int[] busy;
    readonly int[] strips;
    Dictionary<long,int> locations;
    internal ScrollRows(Bitmap b){
        H=b.Height;lum=new byte[Samples*H];busy=new int[H];
        strips=new int[H*Bands];
        // Avoid allocating a full desktop-sized byte array on each tick.
        int width=b.Width;
        int[] pixels=new int[width];
        BitmapData data=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            for(int y=0;y<H;y++) {
                Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),pixels,0,width);
                // Separate columns allow a fixed sidebar, scrollbar or caret to stay still.
                for(int band=0;band<Bands;band++){
                    int left=3+(width-15)*band/Bands,right=3+(width-15)*(band+1)/Bands;
                    int hash=17,variation=0;
                    for(int x=left;x<right;x++){
                        int color=pixels[x]&0xffffff;
                        variation|=color^(pixels[left]&0xffffff);
                        hash=unchecked(hash*16777619^color);
                    }
                    if(variation!=0)strips[y*Bands+band]=hash;
                }
                int level=0;
                for(int x=0;x<Samples;x++){
                    int px=pixels[4+(width-16)*x/Samples];
                    int v=((px&255)+((px>>8)&255)*2+((px>>16)&255))>>2;
                    lum[y*Samples+x]=(byte)v;
                    if(x>0)busy[y]+=Math.Min(48,Math.Abs(level-v));
                    level=v;
                }
            }
        }finally{b.UnlockBits(data);}
    }
    // Only rows unique in the same column can vote. Repeated separators, blank
    // backgrounds and stationary controls cannot anchor a moving document.
    void Index(){
        if(locations!=null)return;
        locations=new Dictionary<long,int>(H*2);
        for(int i=0;i<strips.Length;i++){
            if(strips[i]==0)continue;
            long key=(long)(uint)strips[i]*Bands+i%Bands;
            locations[key]=locations.ContainsKey(key)?-1:i/Bands;
        }
    }
    internal int Locate(ScrollRows next,out int seam){
        seam=0;
        int start=0,end=strips.Length-1;
        while(start<=end&&strips[start]==next.strips[start])start++;
        if(start>end){
            // Uniform rows have no anchor. Do not silently accept a new blank page.
            for(int y=0;y<H;y++)if(Distance(y,next,y,Samples+1)>Samples)return int.MinValue;
            return 0;
        }
        while(end>start&&strips[end]==next.strips[end])end--;
        if(end/Bands-start/Bands<Math.Min(48,H/8))return int.MinValue;
        Index();next.Index();
        int[] votes=new int[H*2];
        int best=0,count=0,second=0;
        foreach(var pair in next.locations){
            int y;
            if(pair.Value<0||!locations.TryGetValue(pair.Key,out y)||y<0||y==pair.Value)continue;
            int delta=y-pair.Value;
            if(Math.Abs(delta)<=H-18)votes[H+delta]++;
        }
        for(int i=1;i<votes.Length;i++){
            if(votes[i]>count){second=count;count=votes[i];best=i-H;}
            else if(votes[i]>second)second=votes[i];
        }
        if(count<5||second*2>=count)return int.MinValue;
        // Check the overlap, including non-unique detail. Place the join inside
        // the actual moving content even with asymmetric fixed headers/footers.
        int matches=0,compared=0,first=H,last=-1;
        for(int y=Math.Max(0,-best);y<H-Math.Max(0,best);y++){
            for(int b=0;b<Bands;b++){
                int a=(y+best)*Bands+b,n=y*Bands+b;
                if(strips[a]==next.strips[a]||next.strips[n]==strips[n])continue;
                if(strips[a]==0&&next.strips[n]==0)continue;
                compared++;
                if(strips[a]==next.strips[n]){
                    matches++;first=Math.Min(first,y);last=y;
                }
            }
        }
        if(matches<5||last-first<4||matches*5<compared*3)return int.MinValue;
        // A repeated list can align its labels while the item numbers differ.
        // Require support from the distinctive rows in the proposed overlap.
        int distinct=0;
        foreach(var pair in next.locations){
            int y=pair.Value;
            if(y<first||y>last)continue;
            int i=y*Bands+(int)(pair.Key%Bands);
            if(next.strips[i]!=strips[i])distinct++;
        }
        if(count*4<distinct)return int.MinValue;
        seam=(first+last+1)/2;
        return best;
    }
    int Distance(int a,ScrollRows next,int b,int limit){
        int d=0;
        int m=a*Samples,n=b*Samples;
        for(int x=0;x<Samples&&d<limit;x++)d+=Math.Min(38,Math.Abs(lum[m+x]-next.lum[n+x]));
        return d;
    }
    // Positive offsets mean the document moved up. Reject matches made only of blank rows.
    internal int Estimate(ScrollRows next,out int seam){
        seam=0;
        if(next.H!=H)return int.MinValue;
        int first=H,last=0,changes=0,unchanged=0,detail=0;
        for(int y=0;y<H;y++){
            bool changed=Distance(y,next,y,Samples+1)>Samples;
            if(busy[y]>100){detail++;if(!changed)unchanged++;}
            if(changed){
                first=Math.Min(first,y);last=y;changes++;
            }
        }
        if(changes<Math.Max(3,H/170)||changes<H/6&&unchanged>detail*.78){
            // A small hover is fine, but a page of changed serial numbers
            // can be invisible to sparse luminance samples.
            int different=0,start=H,end=0;
            for(int i=0;i<strips.Length;i++)if(strips[i]!=next.strips[i]){
                start=Math.Min(start,i/Bands);end=i/Bands;different++;
            }
            return different>H/12&&end-start>H/2?int.MinValue:0;
        }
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
        seam=(top+bottom-best)/2;
        return best;
    }
}
internal sealed class Stitcher : IDisposable {
    // Document coordinates can be negative when starting in the middle of a
    // page. Fixed-height strips avoid copying an ever larger canvas on growth.
    const int TileBits=9,TileHeight=1<<TileBits;
    readonly Dictionary<int,Bitmap> tiles=new Dictionary<int,Bitmap>();
    Bitmap output;
    readonly int width,height,maxHeight;
    int lowest,highest;
    internal int Position {get;private set;}
    internal int ViewTop {get{return Position-lowest;}}
    internal Size Size {get{return new Size(width,height+highest-lowest);}}
    internal Bitmap Image {
        get{
            if(output==null){
                Bitmap result=new Bitmap(width,Size.Height,PixelFormat.Format32bppRgb);
                try{
                    Rectangle all=new Rectangle(Point.Empty,Size);
                    using(Graphics g=Graphics.FromImage(result))Draw(g,all,all);
                    output=result;
                }catch{result.Dispose();throw;}
            }
            return output;
        }
    }
    internal Bitmap TakeImage(){Bitmap result=Image;output=null;return result;}
    internal void Draw(Graphics g,Rectangle target,Rectangle source){
        int start=lowest+source.Top,end=start+source.Height;
        int dest=target.Top;
        for(int y=start;y<end;){
            int local=y&(TileHeight-1),rows=Math.Min(end-y,TileHeight-local);
            int bottom=target.Top+(int)Math.Round((y+rows-start)*(double)target.Height/source.Height);
            if(bottom>dest)g.DrawImage(tiles[y>>TileBits],new Rectangle(target.Left,dest,target.Width,bottom-dest),
                new Rectangle(0,local,width,rows),GraphicsUnit.Pixel);
            dest=bottom;y+=rows;
        }
    }
    void Write(Bitmap frame,int position,int from,int end){
        for(int row=from;row<end;){
            int y=position+row,index=y>>TileBits,local=y&(TileHeight-1);
            int rows=Math.Min(end-row,TileHeight-local);
            Bitmap tile;
            if(!tiles.TryGetValue(index,out tile)){
                tile=new Bitmap(width,TileHeight,PixelFormat.Format32bppRgb);
                tiles.Add(index,tile);
            }
            using(Graphics g=Graphics.FromImage(tile))
                g.DrawImage(frame,new Rectangle(0,local,width,rows),new Rectangle(0,row,width,rows),GraphicsUnit.Pixel);
            row+=rows;
        }
    }
    ScrollRows last;
    readonly List<KeyValuePair<int,ScrollRows>> anchors=new List<KeyValuePair<int,ScrollRows>>();
    internal Stitcher(Bitmap first){
        width=first.Width;height=first.Height;maxHeight=Math.Min(30000,42000000/width);
        last=new ScrollRows(first);Write(first,0,0,height);
        anchors.Add(new KeyValuePair<int,ScrollRows>(0,last));
    }
    int Find(ScrollRows next,out int seam){
        int shift=last.Locate(next,out seam);
        if(shift!=int.MinValue)return shift;
        // A rapid reversal can skip the last viewport. Try previously captured
        // positions before asking the user to scroll back. Never fill a gap.
        for(int i=anchors.Count-1;i>=0;i--){
            var a=anchors[i];
            if(a.Key==Position)continue;
            int delta=a.Value.Locate(next,out seam);
            if(delta==int.MinValue)continue;
            return a.Key+delta-Position;
        }
        return last.Estimate(next,out seam);
    }
    internal int Add(Bitmap frame){
        if(frame.Width!=width||frame.Height!=height)return int.MinValue;
        ScrollRows next=new ScrollRows(frame);
        int seam,dy=Find(next,out seam);
        if(dy==0||dy==int.MinValue)return dy;
        int to=Position+dy;
        int up=Math.Max(0,lowest-to),down=Math.Max(0,to-highest);
        if(up+down>0){
            int newHeight=Size.Height+up+down;
            if(newHeight>maxHeight)throw new InvalidOperationException("已达长度上限，请完成截图");
            if(up>0)Write(frame,to,0,seam);
            else Write(frame,to,seam,height);
            if(output!=null){output.Dispose();output=null;}
            lowest-=up;highest+=down;
            bool nearby=false;
            foreach(var a in anchors)if(Math.Abs(to-a.Key)<height/2){nearby=true;break;}
            if(!nearby)anchors.Add(new KeyValuePair<int,ScrollRows>(to,next));
        }
        last=next;Position=to;
        return dy;
    }
    public void Dispose(){
        foreach(Bitmap tile in tiles.Values)tile.Dispose();
        tiles.Clear();anchors.Clear();
        if(output!=null)output.Dispose();
    }
}
}
