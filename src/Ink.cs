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
        Art.Quality(g);
        Rectangle r=Span(A,B);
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
                        GraphicsState state=g.Save();
                        float sy=Math.Max(.68f,sx);
                        g.TranslateTransform(r.Left,r.Top+(r.Height-measured.Height*sy)/2f);
                        g.ScaleTransform(sx,sy);
                        g.DrawString(Content,f,fill,PointF.Empty,fmt);
                        g.Restore(state);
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
            case Tool.Face:Face(g,Bounds,Mode);break;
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
    internal static void Face(Graphics g,RectangleF rect,int kind){
        if(kind>=Stickers.First){Stickers.Draw(g,rect,kind);return;}
        GraphicsState s=g.Save();g.TranslateTransform(rect.X,rect.Y);g.ScaleTransform(rect.Width/48,rect.Height/48);
        using(Brush yellow=new LinearGradientBrush(new Rectangle(0,0,48,48),Color.FromArgb(255,232,104),Color.FromArgb(255,174,35),90f))
        using(Brush dark=new SolidBrush(Color.FromArgb(79,51,29)))
        using(Brush red=new SolidBrush(Color.FromArgb(239,65,83)))
        using(Brush blue=new SolidBrush(Color.FromArgb(76,171,255)))
        using(Pen p=new Pen(Color.FromArgb(79,51,29),2.6f)){
            p.StartCap=p.EndCap=LineCap.Round;
            if(kind==6)Heart(g,red,3,6,42);
            else if(kind==7||kind==8){
                using(Brush b=new SolidBrush(kind==7?Art.Accent:Art.Red)) g.FillEllipse(b,2,2,44,44);
                Art.Icon(g,kind==7?Tool.Ok:Tool.Cancel,new Rectangle(8,8,32,32),Color.White,3f);
            }else if(kind==9) {
                PointF[] pts=new PointF[10];for(int i=0;i<10;i++){double ang=(i-2.5)*Math.PI/5;double sz=i%2==0?23:11;
                    pts[i]=new PointF(24+(float)(Math.Cos(ang)*sz),25+(float)(Math.Sin(ang)*sz));}
                g.FillPolygon(yellow,pts);
            }else{
                g.FillEllipse(yellow,1,1,46,46);
                if(kind==3){
                    g.FillRectangle(dark,5,15,38,3);Art.Fill(g,new Rectangle(6,15,16,10),4,Art.Ink);Art.Fill(g,new Rectangle(26,15,16,10),4,Art.Ink);
                }else for(int x=15;x<=33;x+=18){
                    if(kind==2)Heart(g,red,x-7,12,14);
                    else if(kind==1||kind==5&&x==33) g.DrawArc(p,x-5,16,10,9,195,150);
                    else {g.FillEllipse(dark,x-2.8f,14,5.6f,8);if(kind==4)g.FillEllipse(blue,x-3,22,6,11);}
                }
                if(kind==4)g.DrawArc(p,17,30,14,10,200,140);
                else if(kind==1||kind==2) {
                    g.FillPie(dark,12,17,24,22,0,180);g.FillPie(red,18,29,12,9,0,180);
                    Art.Fill(g,new Rectangle(14,28,20,4),2,Color.White);
                }else g.DrawArc(p,13,18,22,18,20,140);
                if(kind==5)g.FillEllipse(red,21,35,8,5);
            }
        }g.Restore(s);
    }
    static void Heart(Graphics g,Brush b,float x,float y,float size){
        using(GraphicsPath p=new GraphicsPath()){
            p.AddBezier(x+size/2,y+size*.24f,x-size*.02f,y-size*.32f,x-size*.34f,y+size*.4f,x+size/2,y+size*.91f);
            p.AddBezier(x+size/2,y+size*.91f,x+size*1.34f,y+size*.4f,x+size*1.02f,y-size*.32f,x+size/2,y+size*.24f);
            g.FillPath(b,p);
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
