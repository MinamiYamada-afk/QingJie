using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;

namespace QingJie {
internal sealed class Mark {
    internal Tool Kind;
    internal Point A,B;
    internal List<Point> Path=new List<Point>();
    internal List<Rectangle> Boxes=new List<Rectangle>();
    internal Color Color,Background;
    internal int Width=3,Mode,Number;
    internal string Content="";
    internal Size Measured;
    internal Rectangle TranslatedText;
    // One pixel is reserved for the right margin. A glyph needs at least one more.
    internal const int MinTranslationWidth=2;
    internal static Rectangle Span(Point a,Point b){
        return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));
    }
    internal int FontSize {get{return 10+Width*4;}}
    internal int IconSize {get{return Number>0?Number:24+Width*7;}}
    internal int BrushSize {get{return 10+Width*6;}}
    internal Mark Clone() {
        Mark m=(Mark)MemberwiseClone();m.Path=new List<Point>(Path);m.Boxes=new List<Rectangle>(Boxes);return m;
    }
    internal void Translate(int x,int y) {
        A.Offset(x,y);B.Offset(x,y);
        for(int i=0;i<Path.Count;i++){Point p=Path[i];p.Offset(x,y);Path[i]=p;}
        for(int i=0;i<Boxes.Count;i++){Rectangle r=Boxes[i];r.Offset(x,y);Boxes[i]=r;}
    }
    internal Rectangle Bounds {
        get {
            if(Kind==Tool.Translate)return Span(A,B);
            if(Kind==Tool.Text)return new Rectangle(A,Measured);
            if(Kind==Tool.Face||Kind==Tool.Step){
                int d=Kind==Tool.Step?16+Width*5:IconSize;
                return new Rectangle(A.X-d/2,A.Y-d/2,d,d);
            }
            Rectangle r=Span(A,B);
            if(Kind==Tool.AutoMask&&Boxes.Count>0){
                r=Boxes[0];foreach(Rectangle b in Boxes)r=Rectangle.Union(r,b);return r;
            }
            if(Path.Count>0) {
                foreach(Point pt in Path)r=Rectangle.Union(r,new Rectangle(pt,new Size(1,1)));
            }
            int margin=Kind==Tool.Highlight||Kind==Tool.Mosaic&&Mode==0?BrushSize/2:Width;
            r.Inflate(margin,margin);return r;
        }
    }
    internal bool Hit(Point p){
        if(Kind==Tool.AutoMask){foreach(Rectangle box in Boxes)if(box.Contains(p))return true;return false;}
        Rectangle r=Bounds;r.Inflate(4,4);if(!r.Contains(p))return false;
        if(Kind==Tool.Arrow||Kind==Tool.Line){
            using(Pen pen=new Pen(Color.Black,Width+10))using(GraphicsPath path=new GraphicsPath()){
                path.AddLine(A,B);return path.IsOutlineVisible(p,pen);
            }
        }
        return true;
    }
    internal void Draw(Graphics g,Bitmap pixels) {
        Rectangle r=Span(A,B);
        if(Kind==Tool.Translate){
            TranslatedText=Rectangle.Empty;
            if(Width<MinTranslationWidth||r.Width<=0||r.Height<=0||string.IsNullOrWhiteSpace(Content))return;
        }
        Art.Quality(g);
        using(Pen pen=new Pen(Color,Width)) using(Brush fill=new SolidBrush(Color)) {
            pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
            switch(Kind){
            case Tool.Translate:
                using(Brush back=new SolidBrush(Background))g.FillRectangle(back,r);
                using(StringFormat fmt=new StringFormat(StringFormat.GenericTypographic)){
                    fmt.FormatFlags|=StringFormatFlags.NoWrap|StringFormatFlags.NoClip;
                    fmt.LineAlignment=StringAlignment.Near;
                    float size=Math.Max(5,Math.Min(r.Height*.8f,Number*1.06f));
                    using(Font f=Art.Font(size)){
                        SizeF measured=g.MeasureString(Content,f,int.MaxValue,fmt);
                        float sx=Math.Min(1,(Width-1f)/Math.Max(measured.Width,1));
                        float sy=Math.Max(.68f,sx);
                        float top=r.Top+(r.Height-measured.Height*sy)/2f;
                        GraphicsState state=g.Save();
                        try{
                            g.SetClip(new Rectangle(r.Left,r.Top,Width,r.Height),CombineMode.Intersect);
                            g.TranslateTransform(r.Left,top);
                            g.ScaleTransform(sx,sy);
                            g.DrawString(Content,f,fill,PointF.Empty,fmt);
                            TranslatedText=Rectangle.Ceiling(new RectangleF(r.Left,top,measured.Width*sx,measured.Height*sy));
                        }finally{g.Restore(state);}
                    }
                }
                break;
            case Tool.Box:case Tool.Oval:
                if(r.Width<1||r.Height<1)return;
                if(Kind==Tool.Oval){if(Mode==1)g.FillEllipse(fill,r);else g.DrawEllipse(pen,r);}
                else {if(Mode==1)g.FillRectangle(fill,r);else g.DrawRectangle(pen,r);}break;
            case Tool.Arrow:case Tool.Line:
                if(Kind==Tool.Line||Mode==2)g.DrawLine(pen,A,B);
                else DrawArrow(g,A,B,Width,fill,Mode==1);break;
            case Tool.Pen:case Tool.Highlight:
                using(GraphicsPath points=StrokePath(A,B,Path,Kind==Tool.Highlight?BrushSize*.8f:Width,Mode==1))
                using(Brush brush=new SolidBrush(Kind==Tool.Highlight?Color.FromArgb(100,Color):Color))
                    g.FillPath(brush,points);
                break;
            case Tool.Mosaic:
                if(Mode==2){g.FillRectangle(Brushes.Black,r);break;}
                if(Mode==1&&(r.Width==0||r.Height==0))return;
                using(GraphicsPath region=Mode==0?StrokePath(A,B,Path,BrushSize,false):new GraphicsPath()){
                    if(Mode==1)region.AddRectangle(r);
                    Pixelate(g,pixels,region,Width*2+5);
                }break;
            case Tool.AutoMask:
                using(Brush mask=new SolidBrush(Color.FromArgb(37,44,51)))foreach(Rectangle box in Boxes)g.FillRectangle(mask,box);
                break;
            case Tool.Text:
                using(Font f=Art.Font(FontSize,Mode==1))using(StringFormat sf=new StringFormat(StringFormat.GenericTypographic)) {
                    sf.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces;
                    SizeF sz=g.MeasureString(Content,f,int.MaxValue,sf);
                    Measured=Size.Ceiling(sz);
                    if(Mode==2){Rectangle bg=Bounds;bg.Inflate(4,2);Art.Fill(g,bg,3,Color.FromArgb(200,20,27,29));}
                    g.DrawString(Content,f,fill,A,sf);
                }break;
            case Tool.Step:
                r=Bounds;g.FillEllipse(fill,r);using(Pen white=new Pen(Color.White,1.7f))g.DrawEllipse(white,r);
                Art.Label(g,Number.ToString(),r,r.Height*(Number>99?.36f:.52f),Color.GetBrightness()>.8f?Art.Ink:Color.White,true);break;
            case Tool.Face:Stickers.Draw(g,Bounds,Mode);break;
            }
        }
    }
    static GraphicsPath StrokePath(Point a,Point b,List<Point> path,float width,bool straight) {
        GraphicsPath p=new GraphicsPath(FillMode.Winding);
        if(straight||path.Count<2)p.AddLine(a,b);else p.AddLines(path.ToArray());
        if(p.PointCount>=2&&(a!=b||path.Count>2)) {
            using(Pen brush=new Pen(Color.Black,width)){brush.LineJoin=LineJoin.Round;brush.StartCap=brush.EndCap=LineCap.Round;p.Widen(brush);}
        } else {p.Reset();p.AddEllipse(a.X-width/2,a.Y-width/2,width,width);}
        return p;
    }
    static void DrawArrow(Graphics g,Point a,Point b,int w,Brush brush,bool both) {
        double dx=b.X-a.X,dy=b.Y-a.Y;
        float len=(float)Math.Sqrt(dx*dx+dy*dy);if(len<1)return;
        float head=Math.Min(9+w*3.2f,len*(both?.4f:.72f)),side=head*.45f;
        float shaft=Math.Min(w*.64f,side*.45f);
        GraphicsState state=g.Save();g.TranslateTransform(a.X,a.Y);g.RotateTransform((float)(Math.Atan2(dy,dx)*180/Math.PI));
        List<PointF> pts=new List<PointF>();pts.Add(new PointF(0,0));
        if(both){pts.Add(new PointF(head,-side));pts.Add(new PointF(head*.78f,-shaft));}
        pts.Add(new PointF(len-head*.78f,-shaft));pts.Add(new PointF(len-head,-side));pts.Add(new PointF(len,0));
        pts.Add(new PointF(len-head,side));pts.Add(new PointF(len-head*.78f,shaft));
        if(both){pts.Add(new PointF(head*.78f,shaft));pts.Add(new PointF(head,side));}
        g.FillPolygon(brush,pts.ToArray());g.Restore(state);
    }
    static void Pixelate(Graphics g,Bitmap pixels,GraphicsPath region,int block) {
        Rectangle r=Rectangle.Ceiling(region.GetBounds());
        r.X=Math.Max(0,r.X/block*block);r.Y=Math.Max(0,r.Y/block*block);
        r.Width=(r.Width/block+2)*block;r.Height=(r.Height/block+2)*block;
        r=Rectangle.Intersect(new Rectangle(Point.Empty,pixels.Size),r);if(r.IsEmpty)return;
        using(Bitmap thumb=new Bitmap(Math.Max(1,r.Width/block),Math.Max(1,r.Height/block))) {
            using(Graphics small=Graphics.FromImage(thumb)){
                small.InterpolationMode=InterpolationMode.HighQualityBilinear;
                small.PixelOffsetMode=PixelOffsetMode.Half;
                using(ImageAttributes atr=new ImageAttributes()){
                    atr.SetWrapMode(WrapMode.TileFlipXY);
                    small.DrawImage(pixels,new Rectangle(Point.Empty,thumb.Size),r.X,r.Y,r.Width,r.Height,GraphicsUnit.Pixel,atr);
                }
            }
            GraphicsState state=g.Save();
            g.SetClip(region,CombineMode.Intersect);
            g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(thumb,r,new Rectangle(Point.Empty,thumb.Size),GraphicsUnit.Pixel);
            g.Restore(state);
        }
    }
}
internal sealed class Layers : IDisposable {
    readonly Bitmap source;
    internal Bitmap Original {get{return source;}}
    internal Bitmap Canvas;
    internal List<Mark> Items=new List<Mark>();
    Stack<List<Mark>> undone=new Stack<List<Mark>>();
    List<List<Mark>> past=new List<List<Mark>>();
    internal Layers(Bitmap input){source=input;Canvas=input;}
    internal bool CanUndo{get{return past.Count>0;}}
    internal bool CanRedo{get{return undone.Count>0;}}
    internal void Commit(List<Mark> marks){
        if(past.Count>=100)past.RemoveAt(0);
        past.Add(Items);Items=marks;undone.Clear();Render();
    }
    internal void Change(Mark item,int index=-1){
        List<Mark> next=new List<Mark>(Items);
        if(index<0)next.Add(item);else if(item==null)next.RemoveAt(index);else next[index]=item;
        Commit(next);
    }
    internal void Undo(){
        if(!CanUndo)return;
        undone.Push(Items);Items=past[past.Count-1];past.RemoveAt(past.Count-1);Render();
    }
    internal void Redo(){
        if(!CanRedo)return;
        past.Add(Items);Items=undone.Pop();Render();
    }
    internal void Render(int skip=-1){
        if(Canvas!=source)Canvas.Dispose();
        Canvas=Items.Count>0?Images.Copy(source):source;
        for(int i=0;i<Items.Count;i++)if(i!=skip)using(Graphics g=Graphics.FromImage(Canvas))Items[i].Draw(g,Canvas);
    }
    public void Dispose(){if(Canvas!=source)Canvas.Dispose();source.Dispose();}
}
}
