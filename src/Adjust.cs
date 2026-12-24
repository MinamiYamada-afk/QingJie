using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QingJie {
internal partial class Editor {
    int markHandle=-1;
    static bool BoxHandles(Mark m){
        return m.Kind==Tool.Box||m.Kind==Tool.Oval||m.Kind==Tool.Mosaic&&m.Mode!=0;
    }
    static bool EndHandles(Mark m){return m.Kind==Tool.Arrow||m.Kind==Tool.Line;}
    static bool Adjustable(Mark m){return BoxHandles(m)||EndHandles(m)||m.Kind==Tool.Face||m.Kind==Tool.Text||m.Kind==Tool.Step;}
    Point[] GripPoints(Mark m){
        if(EndHandles(m))return new[]{View(m.A),View(m.B)};
        if(BoxHandles(m))return Handles(View(Mark.Span(m.A,m.B)));
        if(m.Kind==Tool.Face){
            Point[] p=Handles(View(m.Bounds));return new[]{p[0],p[2],p[4],p[6]};
        }
        return new Point[0];
    }
    int GripAt(Point view){
        if(marked<0||marked>=layers.Items.Count)return -1;
        Point[] points=GripPoints(layers.Items[marked]);
        int best=-1,dist=D(8)*D(8);
        for(int i=0;i<points.Length;i++){
            int x=points[i].X-view.X,y=points[i].Y-view.Y;
            if(Math.Abs(x)>D(8)||Math.Abs(y)>D(8))continue;
            if(x*x+y*y<=dist){best=i;dist=x*x+y*y;}
        }
        return best;
    }
    void DrawGrips(Graphics g,Mark m){
        GraphicsState s=g.Save();Art.Quality(g);
        if(!BoxHandles(m)&&!EndHandles(m)){
            Rectangle r=View(m.Bounds);
            if(m.Kind!=Tool.Face)r.Inflate(D(4),D(4));
            using(Pen p=new Pen(Art.Accent,Math.Max(1,D(1)))){p.DashStyle=DashStyle.Dash;g.DrawRectangle(p,r);}
        }
        float d=D(7);
        using(Pen outline=new Pen(Color.FromArgb(145,145,145),Math.Max(1,units)))
        foreach(Point p in GripPoints(m)){
            g.FillEllipse(Brushes.White,p.X-d/2,p.Y-d/2,d,d);
            g.DrawEllipse(outline,p.X-d/2,p.Y-d/2,d,d);
        }
        g.Restore(s);
    }
    int DirectMark(Point p){
        if(!box.Contains(p))return -1;
        if(current==Tool.Move)return MarkAt(p);
        if(current!=Tool.Box&&current!=Tool.Oval&&current!=Tool.Arrow&&current!=Tool.Face&&current!=Tool.Mosaic&&current!=Tool.Text&&current!=Tool.Step)return -1;
        for(int i=layers.Items.Count-1;i>=0;i--){
            Mark m=layers.Items[i];if(m.Kind==current&&Adjustable(m)&&m.Hit(p))return i;
        }
        return -1;
    }
    void StartMark(int index,int grip){
        marked=index;markHandle=grip;draft=layers.Items[index].Clone();drag=Dragging.Mark;
        if(Adjustable(draft)){
            if(current==Tool.Highlight)highlighterColor=colorIndex;
            current=draft.Kind;Mode=draft.Mode;facesExpanded=false;
            widthIndex=Math.Max(0,Array.IndexOf(widths,draft.Width));
            if(current!=Tool.Face&&current!=Tool.Mosaic){
                colorIndex=Array.FindIndex(colors,c=>c.ToArgb()==draft.Color.ToArgb());
                if(colorIndex<0){custom=draft.Color;colorIndex=colors.Length;}
            }
        }
        layers.Render(marked);
    }
    void DragMark(Point p,int dx,int dy){
        Mark src=layers.Items[marked];draft=src.Clone();
        if(markHandle<0){
            Rectangle r=BoxHandles(src)||EndHandles(src)?Mark.Span(src.A,src.B):src.Bounds;
            if(r.Width<=box.Width)dx=Art.Clamp(dx,box.Left-r.Left,box.Right-r.Right);
            if(r.Height<=box.Height)dy=Art.Clamp(dy,box.Top-r.Top,box.Bottom-r.Bottom);
            draft.Translate(dx,dy);return;
        }
        p=Limit(p,box);
        if(EndHandles(src)){if(markHandle==0)draft.A=p;else draft.B=p;return;}
        if(src.Kind==Tool.Face){
            draft.Number=Art.Clamp(2*Math.Max(Math.Abs(p.X-src.A.X),Math.Abs(p.Y-src.A.Y)),12,512);
            return;
        }
        Rectangle b=Mark.Span(src.A,src.B);
        Point opposite=Handles(b)[(markHandle+4)%8];
        if(markHandle==1||markHandle==5){opposite.X=b.Left;p.X=b.Right;}
        else if(markHandle==3||markHandle==7){opposite.Y=b.Top;p.Y=b.Bottom;}
        else if((ModifierKeys&Keys.Shift)!=0){
            int length=Math.Min(Math.Abs(p.X-opposite.X),Math.Abs(p.Y-opposite.Y));
            p=new Point(opposite.X+Math.Sign(p.X-opposite.X)*length,opposite.Y+Math.Sign(p.Y-opposite.Y)*length);
        }
        Rectangle shape=Mark.Span(opposite,p);
        if(shape.Width<2||shape.Height<2)return;
        draft.A=shape.Location;draft.B=new Point(shape.Right,shape.Bottom);
    }
    void RestyleMarked(){
        if(marked<0||marked>=layers.Items.Count)return;
        Mark m=layers.Items[marked];
        if(m.Kind!=current||!Adjustable(m))return;
        if(current==Tool.Mosaic&&Mode==0){marked=-1;return;}
        if(m.Color==Chosen&&m.Width==widths[widthIndex]&&m.Mode==Mode)return;
        m=m.Clone();m.Mode=Mode;m.Color=Chosen;m.Width=widths[widthIndex];
        if(m.Kind==Tool.Face)m.Number=0;
        layers.Change(m,marked);LayoutBar();Invalidate();
    }
}
}
