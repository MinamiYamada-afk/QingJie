using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.Foundation;
using Point=System.Drawing.Point;
using Size=System.Drawing.Size;

namespace QingJie {
internal sealed class WordBox {
    internal string Text;
    internal Rectangle Box;
}
internal class Reading {
    internal readonly List<List<WordBox>> Words=new List<List<WordBox>>();
    internal readonly List<Rectangle> Boxes=new List<Rectangle>();
    internal readonly List<string> Strings=new List<string>();
    // A correction changes translation input, not the pixels underneath it.
    string[] imageText;
    internal string TextOnImage(int row){return imageText==null?Strings[row]:imageText[row];}
    internal string Plain {get{return string.Join(Environment.NewLine,Strings.ToArray());}}
    internal Reading WithText(string[] rows){
        if(rows.Length!=Boxes.Count)throw new ArgumentException("文字行数与图片不一致。");
        var corrected=new Reading{imageText=this.imageText??Strings.ToArray()};
        for(int i=0;i<rows.Length;i++){
            corrected.Strings.Add(rows[i]);corrected.Boxes.Add(Boxes[i]);
            corrected.Words.Add(i<Words.Count&&rows[i]==Strings[i]?Words[i]:new List<WordBox>());
        }
        return corrected;
    }
}
internal static class Recognition {
    internal static byte[] Pixels(Bitmap frame){
        Rectangle r=new Rectangle(Point.Empty,frame.Size);byte[] bytes=new byte[r.Width*r.Height*4];
        BitmapData data=frame.LockBits(r,ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            if(data.Stride==r.Width*4)Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
            else for(int y=0;y<r.Height;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),bytes,y*r.Width*4,r.Width*4);
        }finally{frame.UnlockBits(data);}
        return bytes;
    }
    static Rectangle OriginalSize(Rectangle r,Size source,Size scaled){
        return Rectangle.Intersect(new Rectangle(Point.Empty,source),Rectangle.FromLTRB(
            r.Left*source.Width/scaled.Width,r.Top*source.Height/scaled.Height,
            (r.Right*source.Width+scaled.Width-1)/scaled.Width,(r.Bottom*source.Height+scaled.Height-1)/scaled.Height));
    }
    internal static Reading ReadForTranslation(Bitmap frame){
        using(Bitmap enhanced=Contrast(frame)){
            Bitmap input=enhanced??frame;
            Reading result=Read(input);
            int small=0;
            foreach(Rectangle line in result.Boxes)if(line.Height<16)small++;
            int longest=Math.Max(input.Width,input.Height);
            bool narrow=Math.Min(input.Width,input.Height)<20;
            if(small*2>=result.Boxes.Count&&(longest<=2450||narrow&&longest<=32000/3)){
                double factor=narrow?3.0:Math.Min(3700.0/longest,2.0);
                int w=(int)(input.Width*factor),h=(int)(input.Height*factor);
                using(Bitmap enlarged=Images.Resize(input,w,h)){
                    Reading data=Read(enlarged);
                    for(int i=0;i<data.Boxes.Count;i++){
                        data.Boxes[i]=OriginalSize(data.Boxes[i],input.Size,enlarged.Size);
                        foreach(WordBox word in data.Words[i])word.Box=OriginalSize(word.Box,input.Size,enlarged.Size);
                    }
                    if(data.Boxes.Count>=result.Boxes.Count)result=data;
                }
            }
            LineRecognizer.Refine(input,result);
            return result;
        }
    }
    static Bitmap Contrast(Bitmap frame){
        if((long)frame.Width*frame.Height>8000000)return null;
        int min=255,max=0;
        int step=Math.Max(1,(int)Math.Sqrt(frame.Width*frame.Height/30000.0));
        for(int y=0;y<frame.Height;y+=step)for(int x=0;x<frame.Width;x+=step){
            Color c=frame.GetPixel(x,y);
            int v=(c.R*77+c.G*150+c.B*29)>>8;
            min=Math.Min(min,v);max=Math.Max(max,v);
            if(max-min>=155)return null;
        }
        if(max-min<12)return null;
        float scale=255f/(max-min),offset=-min*scale/255;
        Bitmap enhanced=new Bitmap(frame.Width,frame.Height,PixelFormat.Format32bppRgb);
        using(Graphics g=Graphics.FromImage(enhanced))
        using(ImageAttributes attr=new ImageAttributes()){
            attr.SetColorMatrix(new ColorMatrix{Matrix00=scale,Matrix11=scale,Matrix22=scale,Matrix40=offset,Matrix41=offset,Matrix42=offset});
            g.DrawImage(frame,new Rectangle(Point.Empty,frame.Size),0,0,frame.Width,frame.Height,GraphicsUnit.Pixel,attr);
        }
        return enhanced;
    }
    sealed class ScanRow {
        internal Rectangle Box;
        internal List<WordBox> Words;
        internal string Text;
        internal int Margin;
        internal int Middle {get{return Box.Top+Box.Height/2;}}
    }
    static string Compact(string text){
        return Regex.Replace(text,@"(?<=[\u3400-\u9fff，。、！？：]) +(?=[\u3400-\u9fff，。、！？：])","");
    }
    internal static Reading Read(Bitmap frame){
        OcrEngine engine=OcrEngine.TryCreateFromUserProfileLanguages();
        if(engine==null && OcrEngine.AvailableRecognizerLanguages.Count>0)engine=OcrEngine.TryCreateFromLanguage(OcrEngine.AvailableRecognizerLanguages[0]);
        if(engine==null)throw new InvalidOperationException("Windows 尚未安装文字识别语言包，请在系统的语言选项中安装。");
        int max=Math.Min(3800,(int)OcrEngine.MaxImageDimension);
        if(max<20)throw new InvalidOperationException("系统文字识别组件不可用。");
        int overlap=Math.Min(160,max/3);
        // Very wide single-line strips can lose their first letters when the
        // recognizer downsamples the entire strip to fit its internal window.
        int tileWidth=Math.Min(max,Math.Max(800,frame.Height*16));
        var rows=new List<ScanRow>();
        for(int x=0;x<frame.Width;x+=tileWidth-overlap){
            var column=new List<ScanRow>();
            for(int y=0;y<frame.Height;y+=max-overlap){
                Rectangle area=new Rectangle(x,y,Math.Min(tileWidth,frame.Width-x),Math.Min(max,frame.Height-y));
                int prior=column.Count;
                if(area.Width>=20&&area.Height>=20)foreach(ScanRow row in Scan(frame,engine,area)){
                    // A row can move a few pixels between recognitions. Compare its
                    // actual position, not which side of a fixed cut its centre falls on.
                    int match=y>0&&row.Box.Top<y+overlap?FindOverlap(column,prior,row,false):-1;
                    if(match<0)column.Add(row);
                    else if(row.Margin>column[match].Margin)column[match]=row;
                }
                if(area.Bottom==frame.Height)break;
            }
            int previous=rows.Count;
            foreach(ScanRow row in column){
                int match=x>0&&row.Box.Left<x+overlap?FindOverlap(rows,previous,row,true):-1;
                if(match<0)rows.Add(row);
                else rows[match]=Join(frame,engine,rows[match],row,max);
            }
            if(x+tileWidth>=frame.Width)break;
        }
        if(frame.Width>tileWidth||frame.Height>max){
            rows.Sort((a,b)=>a.Middle.CompareTo(b.Middle));
            for(int i=0;i<rows.Count;){
                int end=i+1;
                while(end<rows.Count&&rows[end].Middle-rows[i].Middle<Math.Min(rows[i].Box.Height,rows[end].Box.Height)*.45)end++;
                rows.Sort(i,end-i,Comparer<ScanRow>.Create((a,b)=>a.Box.Left.CompareTo(b.Box.Left)));
                i=end;
            }
        }
        var reading=new Reading();
        foreach(ScanRow row in rows){
            reading.Strings.Add(row.Text);reading.Boxes.Add(row.Box);reading.Words.Add(row.Words);
        }
        return reading;
    }
    static int FindOverlap(List<ScanRow> existing,int count,ScanRow row,bool across){
        int match=-1,most=0;
        for(int i=count-1;i>=0;i--){
            Rectangle a=existing[i].Box,b=row.Box;
            Rectangle shared=Rectangle.Intersect(a,b);
            int h=Math.Min(a.Height,b.Height);
            if(shared.Height<h*.65||shared.Width<1)continue;
            if(shared.Width<Math.Min(a.Width,b.Width)*.7&&(!across||shared.Width<h))continue;
            int score=shared.Width*shared.Height;
            if(score>most){most=score;match=i;}
        }
        return match;
    }
    static ScanRow Join(Bitmap frame,OcrEngine engine,ScanRow a,ScanRow b,int max){
        Rectangle box=Rectangle.Union(a.Box,b.Box);
        int slack=Math.Max(2,box.Height/5);
        if(a.Box.Right>=box.Right-slack&&a.Box.Left<=box.Left+slack)return a;
        if(b.Box.Left<=box.Left+slack&&b.Box.Right>=box.Right-slack)return b;
        // Both tiles cut through the same line. Re-read the full strip so a
        // split word or a repeated character at the boundary survives intact.
        Rectangle strip=box;strip.Inflate(slack,Math.Max(8,slack));
        strip.Intersect(new Rectangle(Point.Empty,frame.Size));
        if(strip.Width<=max&&strip.Height<=max&&strip.Height>=20&&strip.Width>=20){
            foreach(ScanRow full in Scan(frame,engine,strip))
                if(full.Box.Width>=box.Width-slack*2&&Math.Abs(full.Middle-a.Middle)<box.Height*.5)return full;
        }
        // Longer than the engine limit: join at a common word in the overlap.
        int cut=(a.Box.Right+b.Box.Left)/2;
        int distance=int.MaxValue;
        foreach(var l in a.Words)if(l.Box.Right>=b.Box.Left)
            foreach(var r in b.Words){
                if(r.Box.Left>=a.Box.Right)break;
                int delta=Math.Abs(l.Box.Right-(a.Box.Right+b.Box.Left)/2);
                if(delta>=distance||l.Text!=r.Text||Math.Abs(l.Box.Right-r.Box.Right)>slack)continue;
                cut=(l.Box.Right+r.Box.Right)/2;distance=delta;
            }
        var words=a.Words.FindAll(w=>w.Box.Left+w.Box.Width/2<cut);
        words.AddRange(b.Words.FindAll(w=>w.Box.Left+w.Box.Width/2>=cut));
        if(words.Count==0)return a;
        return new ScanRow{Box=box,Words=words,Text=Compact(string.Join(" ",words.ConvertAll(w=>w.Text)))};
    }
    static List<ScanRow> Scan(Bitmap frame,OcrEngine engine,Rectangle area){
        int x=area.X,y=area.Y;
        var rows=new List<ScanRow>();
        using(Bitmap part=Images.Copy(frame,area))
        using(DataWriter writer=new DataWriter()){
            writer.WriteBytes(Pixels(part));
            using(SoftwareBitmap src=SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),BitmapPixelFormat.Bgra8,part.Width,part.Height,BitmapAlphaMode.Ignore)){
                var job=engine.RecognizeAsync(src);
                try {
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    while(job.Status==AsyncStatus.Started){
                        if(timer.ElapsedMilliseconds>20000){job.Cancel();throw new TimeoutException("文字识别超时，请缩小选区。");}
                        System.Threading.Thread.Sleep(10);
                    }
                    OcrResult result=job.GetResults();
                    foreach(OcrLine line in result.Lines){
                        Rectangle bounds=Rectangle.Empty;
                        var words=new List<WordBox>();
                        foreach(OcrWord word in line.Words){
                            Rect pos=word.BoundingRect;
                            Rectangle rect=new Rectangle(x+(int)pos.X,y+(int)pos.Y,(int)Math.Ceiling(pos.Width),(int)Math.Ceiling(pos.Height));
                            bounds=bounds.IsEmpty?rect:Rectangle.Union(bounds,rect);
                            words.Add(new WordBox{Text=word.Text,Box=rect});
                        }
                        if(bounds.IsEmpty)continue;
                        rows.Add(new ScanRow{Box=bounds,Words=words,Text=Compact(line.Text),
                            Margin=Math.Min(bounds.Top-area.Top,area.Bottom-bounds.Bottom)});
                    }
                } finally {job.Close();}
            }
        }
        return rows;
    }
    internal static string Codes(Bitmap frame){
        var reader=new ZXing.BarcodeReader();
        reader.AutoRotate=true;reader.Options.TryHarder=true;reader.Options.TryInverted=true;
        List<string> values=new List<string>();
        for(int y=0;y<frame.Height;y+=2160) {
            Rectangle r=new Rectangle(0,y,frame.Width,Math.Min(frame.Height-y,2800));
            using(Bitmap part=Images.Copy(frame,r)){
                ZXing.Result[] hits=reader.DecodeMultiple(part);
                if(hits==null||hits.Length==0){
                    var res=reader.Decode(part);if(res!=null)hits=new ZXing.Result[]{res};
                }
                if(hits!=null)foreach(var hit in hits)if(!values.Contains(hit.Text))values.Add(hit.Text);
            }
            if(r.Bottom==frame.Height)break;
        }
        return string.Join(Environment.NewLine+Environment.NewLine,values.ToArray());
    }
    // Estimate a chat pane's flat background, then locate isolated square image components.
    internal static List<Rectangle> Avatars(Bitmap src){
        List<Rectangle> result=new List<Rectangle>();
        float ratio=Math.Max(1.0f,Math.Max(src.Width/850f,src.Height/6400f));
        using(Bitmap scaled=Images.Resize(src,Math.Max(1,(int)(src.Width/ratio)),Math.Max(1,(int)(src.Height/ratio)))){
            int w=scaled.Width,h=scaled.Height;
            byte[] pix=Pixels(scaled);int[] hist=new int[4096];int bg=0;
            for(int i=0;i<pix.Length;i+=16) {
                int slot=(pix[i]>>4)|((pix[i+1]>>4)<<4)|((pix[i+2]>>4)<<8);
                hist[slot]++;if(hist[slot]>hist[bg])bg=slot;
            }
            if(hist[bg]<w*h*.035)return result;
            int bb=(bg&15)*16+8,gg=((bg>>4)&15)*16+8,rr=(bg>>8)*16+8;
            byte[] mask=new byte[w*h];
            for(int i=0;i<mask.Length;i++) {
                int j=i*4;
                if(Math.Max(Math.Max(Math.Abs(pix[j]-bb),Math.Abs(pix[j+1]-gg)),Math.Abs(pix[j+2]-rr))>31)mask[i]=1;
            }
            int[] q=new int[w*h];
            int min=Math.Max(12,(int)(22/ratio)),max=Math.Min((int)(125/ratio),Math.Max(16,w/4));
            for(int i=0;i<mask.Length;i++){
                if(mask[i]==0)continue;
                int x0=i%w,x1=x0,y0=i/w,y1=y0,head=0,tail=1,edges=0;
                q[0]=i;mask[i]=0;
                while(head<tail){
                    int v=q[head++],x=v%w,y=v/w;
                    x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);
                    if(x>0&&Math.Abs(pix[4*v+2]-pix[4*v-2])+Math.Abs(pix[4*v+1]-pix[4*v-3])>28)edges++;
                    if(x>0&&mask[v-1]!=0){q[tail++]=v-1;mask[v-1]=0;}
                    if(x<w-1&&mask[v+1]!=0){q[tail++]=v+1;mask[v+1]=0;}
                    if(y>0&&mask[v-w]!=0){q[tail++]=v-w;mask[v-w]=0;}
                    if(y<h-1&&mask[v+w]!=0){q[tail++]=v+w;mask[v+w]=0;}
                }
                int cw=x1-x0+1,ch=y1-y0+1;
                if(cw<min||ch<min||cw>max||ch>max||cw<ch*.76||cw>ch*1.30||tail<cw*ch*.54||edges<cw*1.25)continue;
                if(x0>w*.26&&x1<w*.74)continue;
                int extra=Math.Max(3,cw/8);
                Rectangle box=Rectangle.FromLTRB((int)((x0-extra)*ratio),(int)((y0-extra)*ratio),(int)((x1+extra+1)*ratio),(int)((y1+extra+1)*ratio));
                result.Add(Rectangle.Intersect(new Rectangle(Point.Empty,src.Size),box));
            }
        }
        return result;
    }
    internal static List<Rectangle> Masks(Bitmap src,out bool usedOcr) {
        List<Rectangle> faces=Avatars(src);
        usedOcr=false;
        Reading data;
        try{data=Read(src);usedOcr=true;}catch(Exception){return faces;}
        // Do not treat individual square glyphs in an OCR line as chat portraits.
        faces.RemoveAll(delegate(Rectangle face){
            foreach(Rectangle line in data.Boxes){
                if(line.Width<face.Width*1.6||line.Height<face.Height*.48)continue;
                Rectangle overlap=Rectangle.Intersect(face,line);
                if(overlap.Width>face.Width*.52&&overlap.Height>face.Height*.50)return true;
            }
            return false;
        });
        List<Rectangle> mask=new List<Rectangle>(faces);
        for(int i=0;i<data.Strings.Count;i++){
            Rectangle b=data.Boxes[i];
            string line=Regex.Replace(data.Strings[i],@"\s","");bool redact=Regex.IsMatch(line,@"(?:\d[-‐·]*){7,}|[\w.+-]+@[\w.-]+\.\w+|(?:[\u4e00-\u9fff]{1,6}号(?=[：:]|[A-Za-z0-9_-]{4,})|账号|帐号|用户名|手机号|身份证|验证码|银行卡|住址|收件人|联系人)[：:]?");
            if(!redact)foreach(Rectangle avatar in faces){
                int gap=b.Left-avatar.Right;
                if(gap>-avatar.Width*.20&&gap<avatar.Width*.65&&b.Height<avatar.Height*.47&&
                    b.Top>=avatar.Top-avatar.Height*.12&&b.Bottom<=avatar.Top+avatar.Height*.53){redact=true;break;}
            }
            if(redact){
                int pad=Math.Max(7,(int)Math.Ceiling(b.Height*.34));
                b.Inflate(pad,pad);
                mask.Add(Rectangle.Intersect(new Rectangle(Point.Empty,src.Size),b));
            }
        }
        return mask;
    }
    internal static bool SelfTest() {
        using(Bitmap sample=new ZXing.BarcodeWriter{Format=ZXing.BarcodeFormat.QR_CODE,Options=new ZXing.Common.EncodingOptions{Width=260,Height=260}}.Write("QINGJIE_2026")) {
            return Codes(sample).Contains("QINGJIE_2026");
        }
    }
}
}
