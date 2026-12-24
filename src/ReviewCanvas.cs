using System;
using System.Drawing;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QingJie {
internal sealed partial class ReviewCanvas : Control {
    internal Bitmap Picture;
    internal bool Busy;
    internal TextSelection Document;
    internal Action<int,int> Pick;
    internal List<RectangleF> Highlights=new List<RectangleF>();
    bool selecting;
    int anchor;
    int turns;
    Point down;
    PointF pan,panStart;
    float scale;
    bool moving;
    internal ReviewCanvas(){
        DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(247,247,247);
        TabStop=true;Cursor=Cursors.Hand;
    }
    int ImageWidth {get{return turns%2==0?Picture.Width:Picture.Height;}}
    int ImageHeight {get{return turns%2==0?Picture.Height:Picture.Width;}}
    internal float Zoom {get{return scale>0?scale:Math.Min(Width/(float)ImageWidth,Height/(float)ImageHeight);}}
    internal void Fit(){scale=0;pan=PointF.Empty;Invalidate();}
    internal void Rotate(){turns=(turns+1)%4;Fit();}
    internal Bitmap Export(){
        Bitmap result=Images.Copy(Picture);
        if(turns!=0)result.RotateFlip((RotateFlipType)turns);
        return result;
    }
    internal void ZoomBy(float factor){ZoomAt(factor,new Point(Width/2,Height/2));}
    void ZoomAt(float factor,Point pt){
        float before=Zoom;
        if(before<=0)return;
        scale=factor==0?1:Math.Max(.01f,Math.Min(20,before*factor));
        pan.X=(pt.X-Width/2f)*(1-scale/before)+pan.X*scale/before;
        pan.Y=(pt.Y-Height/2f)*(1-scale/before)+pan.Y*scale/before;
        Constrain();Invalidate();
    }
    void Constrain(){
        if(Picture==null)return;
        float dx=Math.Max(0,(ImageWidth*Zoom-Width)/2),dy=Math.Max(0,(ImageHeight*Zoom-Height)/2);
        pan.X=Math.Max(-dx,Math.Min(dx,pan.X));pan.Y=Math.Max(-dy,Math.Min(dy,pan.Y));
    }
    internal Matrix Placement(){
        Matrix m=new Matrix();
        m.Translate(Width/2f+pan.X,Height/2f+pan.Y);
        m.Scale(Zoom,Zoom);m.Rotate(turns*90);
        m.Translate(-Picture.Width/2f,-Picture.Height/2f);
        return m;
    }
    PointF ImagePoint(Point point){
        PointF[] p={point};
        using(Matrix m=Placement()){m.Invert();m.TransformPoints(p);}
        return p[0];
    }
    internal void Highlight(int start,int length,bool reveal){
        Highlights=Document==null?new List<RectangleF>():Document.Regions(start,length);
        if(reveal&&Highlights.Count>0){
            RectangleF r=Highlights[0];
            PointF[] p={new PointF(r.Left+r.Width/2,r.Top+r.Height/2)};
            using(Matrix transform=Placement())transform.TransformPoints(p);
            if(!ClientRectangle.Contains(Point.Round(p[0]))){
                pan.X+=Width/2f-p[0].X;pan.Y+=Height/2f-p[0].Y;Constrain();
            }
        }
        Invalidate();
    }
    protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);Constrain();}
    protected override void OnPaint(PaintEventArgs e){
        if(Picture==null||Width<1||Height<1)return;
        Graphics g=e.Graphics;GraphicsState state=g.Save();
        using(Matrix transform=Placement())g.Transform=transform;
        g.InterpolationMode=Zoom<1?InterpolationMode.HighQualityBicubic:InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        Rectangle r=new Rectangle(Point.Empty,Picture.Size);
        using(var attr=new System.Drawing.Imaging.ImageAttributes()){
            attr.SetWrapMode(WrapMode.TileFlipXY);g.DrawImage(Picture,r,0,0,r.Width,r.Height,GraphicsUnit.Pixel,attr);
        }
        if(Highlights.Count>0){
            using(Brush tint=new SolidBrush(Color.FromArgb(96,45,136,254)))
                foreach(RectangleF highlight in Highlights)g.FillRectangle(tint,highlight);
        }
        g.Restore(state);
        if(Busy)Art.Progress(g,ClientRectangle,Art.Scale(),"翻译中");
    }
    protected override void OnMouseWheel(MouseEventArgs e){ZoomAt(e.Delta>0?1.2f:1/1.2f,e.Location);}
    protected override void OnMouseDown(MouseEventArgs e){
        Focus();
        if(Busy||e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Middle)return;
        PointF p=ImagePoint(e.Location);
        TextSelection.Row hit=Document==null||e.Button==MouseButtons.Middle?null:Document.Find(p,false);
        if(hit!=null){
            if(e.Clicks==2){Pick(hit.Start,hit.Length);return;}
            anchor=hit.Position(p.X);selecting=true;Capture=true;
            Pick(anchor,0);return;
        }
        if(Pick!=null&&e.Button==MouseButtons.Left)Pick(0,0);
        if(e.Clicks==2){if(scale==0)ZoomAt(0,e.Location);else Fit();return;}
        down=e.Location;panStart=pan;Capture=true;moving=true;
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture){moving=false;selecting=false;}base.OnMouseCaptureChanged(e);
    }
    void Extend(Point at){
        if(Document==null)return;
        PointF p=ImagePoint(at);
        TextSelection.Row hit=Document.Find(p,true);
        if(hit==null)return;
        int last=hit.Position(p.X);
        Pick(Math.Min(anchor,last),Math.Abs(last-anchor));
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(selecting){Extend(e.Location);return;}
        if(!moving){
            Cursor=Document!=null&&Document.Find(ImagePoint(e.Location),false)!=null?Cursors.IBeam:Cursors.Hand;
            return;
        }
        pan=new PointF(panStart.X+e.X-down.X,panStart.Y+e.Y-down.Y);Constrain();Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(selecting)Extend(e.Location);
        moving=false;selecting=false;Capture=false;
        base.OnMouseUp(e);
    }
}
}
