using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QingJie {
internal partial class Editor : Form {
    internal Bitmap Pinned;
    internal Point PinLocation;
    internal bool Finished;
    readonly Rectangle desk,full;
    readonly bool live;
    readonly float units;
    readonly List<Rectangle> windows;
    internal readonly Layers layers;
    float zoom=1;
    Point origin,mouse;
    internal Rectangle box;
    internal bool chosen;
    bool working,space;
    string status="";
    readonly Timer noticeTimer=new Timer{Interval=2450};
    enum Dragging {None,Choose,Move,Resize,Draw,Mark,Pan}
    Dragging drag;
    MouseButtons dragButton;
    Point start,down,oldOrigin;
    Rectangle before;
    bool chosenBeforeDrag;
    int handle=-1,marked=-1,editing=-1;
    Mark draft;
    TextBox editor;
    Point textStart;
    static readonly Keys[] letters={Keys.V,Keys.R,Keys.O,Keys.E,Keys.A,Keys.B,Keys.H,Keys.M,Keys.T,Keys.N};
    internal Editor(Bitmap bitmap,Rectangle screen,List<Rectangle> candidates) {
        live=candidates!=null;windows=candidates;desk=screen;full=new Rectangle(Point.Empty,bitmap.Size);
        layers=new Layers(bitmap);
        progress.Tick+=delegate{Invalidate(Art.ProgressArea(View(box),units));};
        Text=live?"轻截 · 截图":"轻截 · 编辑";Icon=Images.AppIcon;
        AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=false;KeyPreview=true;
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;TopMost=true;
        BackColor=Color.FromArgb(40,46,49);DoubleBuffered=true;
        SetStyle(ControlStyles.ResizeRedraw|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
        MaximumSize=screen.Size;Bounds=screen;
        units=Math.Max(.78f,Math.Min(Art.Scale(Cursor.Position),Screen.FromPoint(Cursor.Position).Bounds.Width/800f));
        mouse=new Point(Cursor.Position.X-desk.X,Cursor.Position.Y-desk.Y);
        if(!live){
            zoom=Math.Min(1,Math.Min((Width-D(64))/(float)full.Width,(Height-D(208))/(float)full.Height));
            origin=new Point((Width-(int)(zoom*full.Width))/2,(Height-D(86)-(int)(zoom*full.Height))/2);
            chosen=true;box=full;toolOrigin=new Point(Width/2,Height/2);
            LayoutBar();
        }else box=Suggest(mouse);
        noticeTimer.Tick+=delegate{noticeTimer.Stop();status="";Invalidate();};
        hoverTimer.Tick+=delegate{hoverTimer.Stop();hoverReady=true;Invalidate();};
    }
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Native.Round(Handle,false);}
    protected override void OnShown(EventArgs e){base.OnShown(e);Bounds=desk;Focus();Cursor=live?Cursors.Cross:Cursors.Default;}
    internal int D(float n){return (int)Math.Round(n*units);}
    Point View(Point p){return new Point((int)Math.Round(p.X*zoom)+origin.X,(int)Math.Round(p.Y*zoom)+origin.Y);}
    Rectangle View(Rectangle r){Point a=View(r.Location),b=View(new Point(r.Right,r.Bottom));return Rectangle.FromLTRB(a.X,a.Y,b.X,b.Y);}
    Point ToImage(Point p){return new Point((int)Math.Floor((p.X-origin.X)/zoom),(int)Math.Floor((p.Y-origin.Y)/zoom));}
    Point Limit(Point p,Rectangle r){return new Point(Art.Clamp(p.X,r.Left,r.Right),Art.Clamp(p.Y,r.Top,r.Bottom));}
    Rectangle Suggest(Point p) {
        if(!live)return full;
        foreach(Rectangle r in windows)if(r.Contains(p))return r;
        return Monitor(p);
    }
    void Badge(Graphics g,string s,Rectangle r) {
        Art.Fill(g,r,D(5),Color.FromArgb(235,29,36,40));Art.Label(g,s,r,D(13),Color.White);
    }
    internal void Notice(string info,bool persistent=false) {
        status=info;noticeTimer.Stop();if(!persistent)noticeTimer.Start();Invalidate();
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g=e.Graphics;
        if(scrolling){DrawScroll(g);return;}
        g.Clear(BackColor);
        if(zoom==1)g.DrawImageUnscaled(layers.Canvas,origin);
        else {
            g.InterpolationMode=zoom<1?InterpolationMode.HighQualityBilinear:InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(layers.Canvas,View(full),full,GraphicsUnit.Pixel);
        }
        Rectangle r=View(box);
        if(TranslatedVisible)g.DrawImage(translated,r,new Rectangle(Point.Empty,translated.Size),GraphicsUnit.Pixel);
        if(draft!=null) {
            GraphicsState state=g.Save();g.SetClip(r,CombineMode.Intersect);g.TranslateTransform(origin.X,origin.Y);g.ScaleTransform(zoom,zoom);
            draft.Draw(g,layers.Canvas);g.Restore(state);
        }
        if(!chosen||box!=full||live) {
            using(Brush veil=new SolidBrush(Color.FromArgb(135,0,0,0))) {
                GraphicsState state=g.Save();
                if(!r.IsEmpty)g.ExcludeClip(r);g.FillRectangle(veil,ClientRectangle);g.Restore(state);
            }
        }
        if(r.Width>0&&r.Height>0){
            g.SmoothingMode=SmoothingMode.None;g.PixelOffsetMode=PixelOffsetMode.Default;
            using(Pen p=new Pen(Art.Bright,Math.Max(2,D(1.5f))))g.DrawRectangle(p,r.X,r.Y,r.Width-1,r.Height-1);
            if(chosen&&translation==null&&drag!=Dragging.Draw&&drag!=Dragging.Mark&&marked<0&&current==Tool.Move){
                foreach(Point pt in Handles(r)) {
                    Rectangle knob=new Rectangle(pt.X-D(3),pt.Y-D(3),D(7),D(7));
                    using(Brush b=new SolidBrush(Art.Accent))g.FillRectangle(b,knob);
                    g.DrawRectangle(Pens.White,knob);
                }
            }
            if(marked>=0&&marked<layers.Items.Count)DrawGrips(g,draft??layers.Items[marked]);
            Art.Quality(g);
            string size=box.Width+" × "+box.Height+(!live?"    "+Math.Round(zoom*100,1)+"%":"");
            Rectangle m=Monitor(chosen?toolOrigin:mouse);int w=D(live?118:182);
            int y=r.Y-D(21);
            bool inside=y<m.Top;
            Rectangle label=new Rectangle(Art.Clamp(r.X+D(6),m.Left+3,m.Right-w-3),inside?m.Top+D(7):y,w,D(18));
            if(!label.IntersectsWith(tools)){
                if(inside)Art.Fill(g,label,D(4),Color.FromArgb(150,0,0,0));
                Art.Label(g,size,label,D(12),Color.White,false,inside?StringAlignment.Center:StringAlignment.Near);
            }
        }
        if(chosen&&drag==Dragging.None)DrawToolbar(g);
        if(live&&(!chosen||drag==Dragging.Resize))Magnifier(g);
        if(progress.Enabled)Art.Progress(g,r,units,runningTool==Tool.Translate?"翻译中":"提取中");
        if(!live&&translation==null&&origin.Y>D(51)&&drag==Dragging.None&&status=="")
            Art.Label(g,"滚轮缩放或浏览长图    ·    空格拖动平移    ·    拖动边框裁剪",new Rectangle(0,D(7),Width,D(31)),D(13),Color.FromArgb(209,224,225));
        if(status.Length!=0){
            Rectangle mon=Monitor(chosen?toolOrigin:mouse);
            int w=Math.Min(mon.Width-D(32),Math.Max(D(160),D(32+status.Length*14)));
            Badge(g,status,new Rectangle(mon.X+(mon.Width-w)/2,mon.Top+D(56),w,D(42)));
        }
    }
    string HexAt(Point at){
        Point p=Limit(ToImage(at),new Rectangle(0,0,full.Width-1,full.Height-1));
        return "#"+(layers.Canvas.GetPixel(p.X,p.Y).ToArgb()&0xFFFFFF).ToString("X6");
    }
    void Magnifier(Graphics g){
        Rectangle screen=Monitor(mouse);int w=D(136),h=w+D(69),x=mouse.X+D(14),y=mouse.Y+D(14);
        if(x+w>screen.Right-D(8))x=mouse.X-D(14)-w;
        if(y+h>screen.Bottom-D(8))y=mouse.Y-D(14)-h;
        Rectangle panel=new Rectangle(x,y,w,h);Art.Quality(g);Panel(g,panel);
        int scale=Math.Max(4,D(7)),cx=x+w/2,cy=y+w/2;
        Rectangle crop=new Rectangle(cx-21*scale/2,cy-21*scale/2,21*scale,21*scale);
        GraphicsState s=g.Save();
        using(GraphicsPath path=Art.Rounded(panel,D(7)))g.SetClip(path,CombineMode.Intersect);
        g.SetClip(new Rectangle(x,y,w,w),CombineMode.Intersect);
        g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(layers.Canvas,crop,new Rectangle(mouse.X-10,mouse.Y-10,21,21),GraphicsUnit.Pixel);
        g.SmoothingMode=SmoothingMode.None;
        using(Pen pen=new Pen(Art.Bright,Math.Max(1,D(1)))){
            g.DrawLine(pen,x,cy,x+w,cy);g.DrawLine(pen,cx,y,cx,y+w);
        }
        g.Restore(s);
        string[] values={(mouse.X+desk.X)+", "+(mouse.Y+desk.Y),HexAt(mouse)};
        for(int i=0;i<2;i++){
            Rectangle row=new Rectangle(x+D(8),y+w+D(3+i*20),w-D(16),D(19));
            Art.Label(g,i==0?"坐标":"色值",row,D(12),Art.Muted,false,StringAlignment.Near);
            Art.Label(g,values[i],row,D(12),Art.Ink,false,StringAlignment.Far);
        }
        Art.Label(g,"按 Ctrl+C 复制色值",new Rectangle(x,y+h-D(26),w,D(22)),D(11),Color.Gray);
    }
    static Point[] Handles(Rectangle r){
        int x=r.Left,y=r.Top,u=r.Right,v=r.Bottom,c=x+r.Width/2,d=y+r.Height/2;
        return new[]{new Point(x,y),new Point(c,y),new Point(u,y),new Point(u,d),new Point(u,v),new Point(c,v),new Point(x,v),new Point(x,d)};
    }
    int OnHandle(Point p){
        Rectangle r=View(box);Point[] pts=Handles(r);int d=D(6);
        for(int i=0;i<8;i++)if(Math.Abs(pts[i].X-p.X)<=d&&Math.Abs(pts[i].Y-p.Y)<=d)return i;
        if(p.Y>=r.Top&&p.Y<=r.Bottom){if(Math.Abs(p.X-r.Left)<=D(3))return 7;if(Math.Abs(p.X-r.Right)<=D(3))return 3;}
        if(p.X>=r.Left&&p.X<=r.Right){if(Math.Abs(p.Y-r.Top)<=D(3))return 1;if(Math.Abs(p.Y-r.Bottom)<=D(3))return 5;}
        return -1;
    }
    void CursorAt(Point p) {
        if(working){Cursor=Cursors.WaitCursor;return;}
        if(!live&&space){Cursor=Cursors.Hand;return;}
        if(!chosen){Cursor=Cursors.Cross;return;}
        if(InBar(p)){ButtonZone b=FindButton(p);Cursor=b!=null&&!b.Disabled?Cursors.Hand:Cursors.Default;return;}
        if(translation!=null){Cursor=Cursors.Default;return;}
        int grip=GripAt(p);
        if(grip>=0){
            Mark target=layers.Items[marked];
            Cursor=EndHandles(target)?Cursors.Cross:new[]{Cursors.SizeNWSE,Cursors.SizeNS,Cursors.SizeNESW,Cursors.SizeWE}[(target.Kind==Tool.Face?grip*2:grip)%4];
            return;
        }
        if(DirectMark(ToImage(p))>=0){Cursor=Cursors.SizeAll;return;}
        int n=OnHandle(p);
        if(n>=0){Cursor=new[]{Cursors.SizeNWSE,Cursors.SizeNS,Cursors.SizeNESW,Cursors.SizeWE}[n%4];return;}
        Cursor=!View(box).Contains(p)?Cursors.Cross:current==Tool.Move?Cursors.SizeAll:current==Tool.Text?Cursors.IBeam:Cursors.Cross;
    }
    int MarkAt(Point p){
        for(int i=layers.Items.Count-1;i>=0;i--)if(layers.Items[i].Hit(p))return i;return -1;
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if(working||drag!=Dragging.None)return;
        mouse=e.Location;
        if(scrolling){
            if(e.Button==MouseButtons.Right)Do(Tool.Cancel);
            else if(e.Button==MouseButtons.Left)Press(FindButton(mouse));
            return;
        }
        if(e.Button==MouseButtons.Right){Back();return;}
        if(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Middle)return;
        if(chosen&&InBar(mouse)){Press(FindButton(mouse));return;}
        if(facesExpanded){FoldFaces();return;}
        if(translation!=null){
            if(e.Clicks>1&&View(box).Contains(mouse)&&!CorrectTranslation(ToImage(mouse)))Do(Tool.Ok);
            return;
        }
        bool wasText=editor!=null;
        if(wasText)CommitText();
        down=e.Location;start=Limit(ToImage(mouse),full);before=box;oldOrigin=origin;
        if(!live&&(e.Button==MouseButtons.Middle||space)){drag=Dragging.Pan;dragButton=e.Button;Capture=true;return;}
        if(e.Button!=MouseButtons.Left)return;
        if(chosen&&e.Clicks>1&&box.Contains(start)&&GripAt(mouse)<0){
            int i=MarkAt(start);
            if(i>=0&&layers.Items[i].Kind==Tool.Text)TextAt(layers.Items[i].A,i);
            else Do(Tool.Ok);
            return;
        }
        int grip=chosen?GripAt(mouse):-1;
        int hit=grip>=0?marked:chosen?DirectMark(start):-1;
        handle=chosen?OnHandle(mouse):-1;
        if(hit>=0&&(grip>=0||handle<0)){StartMark(hit,grip);dragButton=e.Button;Capture=true;Invalidate();return;}
        marked=-1;
        if(handle!=-1){drag=Dragging.Resize;}
        else if(!chosen||!box.Contains(start)){
            if(!live&&!View(full).Contains(mouse))return;
            chosenBeforeDrag=chosen;chosen=false;drag=Dragging.Choose;box=Rectangle.Empty;LayoutBar();
        }else if(current==Tool.Move){
            drag=Dragging.Move;
        }else if(current==Tool.Text){
            if(!wasText)TextAt(start,-1);return;
        }else{
            draft=new Mark{A=start,B=start,Kind=current,Mode=Mode,Color=Chosen,Width=widths[widthIndex]};
            if(current==Tool.Step){draft.Number=1;foreach(Mark mark in layers.Items)if(mark.Kind==Tool.Step)draft.Number=Math.Max(draft.Number,mark.Number+1);}
            if(current==Tool.Pen||current==Tool.Highlight||current==Tool.Mosaic&&Mode==0)draft.Path.Add(start);
            drag=Dragging.Draw;
        }
        dragButton=e.Button;Capture=true;Invalidate();
    }
    void MoveBox(int x,int y,Rectangle src){
        box=new Rectangle(Art.Clamp(src.X+x,0,full.Width-src.Width),Art.Clamp(src.Y+y,0,full.Height-src.Height),src.Width,src.Height);
    }
    void DragMove(Point at){
        Point p=Limit(ToImage(at),full);
        int dx=p.X-start.X,dy=p.Y-start.Y;
        switch(drag){
        case Dragging.Pan:origin=new Point(oldOrigin.X+at.X-down.X,oldOrigin.Y+at.Y-down.Y);ConstrainOrigin();break;
        case Dragging.Choose:box=Mark.Span(start,p);break;
        case Dragging.Resize:
            Point[] corners=Handles(before);Point fixedPt=corners[(handle+4)%8];
            if(handle==1||handle==5){fixedPt.X=before.Left;p.X=before.Right;}
            if(handle==3||handle==7){fixedPt.Y=before.Top;p.Y=before.Bottom;}
            box=Mark.Span(fixedPt,p);break;
        case Dragging.Move:MoveBox(dx,dy,before);break;
        case Dragging.Mark:
            DragMark(p,dx,dy);break;
        case Dragging.Draw:
            p=Limit(p,box);
            bool shift=(ModifierKeys&Keys.Shift)!=0;
            if(shift&&(current==Tool.Box||current==Tool.Oval)){
                int length=Math.Min(Math.Abs(dx),Math.Abs(dy));p=Limit(new Point(start.X+Math.Sign(dx)*length,start.Y+Math.Sign(dy)*length),box);
            }
            if(shift&&(current==Tool.Pen||current==Tool.Highlight||current==Tool.Arrow)){
                if(current!=Tool.Arrow)draft.Mode=1;
                double angle=Math.Round(Math.Atan2(dy,dx)*4/Math.PI)*Math.PI/4;
                double length=Math.Sqrt(dx*(double)dx+dy*(double)dy);
                p=Limit(new Point(start.X+(int)Math.Round(Math.Cos(angle)*length),start.Y+(int)Math.Round(Math.Sin(angle)*length)),box);
            }
            draft.B=p;
            if(current==Tool.Face||current==Tool.Step)draft.A=p;
            if(draft.Path.Count>0&&draft.Path[draft.Path.Count-1]!=p)draft.Path.Add(p);
            break;
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(working)return;
        if(scrolling){
            bool inPreview=preview.Contains(mouse);
            mouse=e.Location;ButtonZone last=hoverButton;TrackTip(mouse);
            Cursor=hoverButton==null?Cursors.Default:Cursors.Hand;
            if(hoverButton!=last){Invalidate(tools);Invalidate(scrollLayout.Hint);}
            if(inPreview!=preview.Contains(mouse))Invalidate(preview);
            return;
        }
        mouse=e.Location;
        if(drag!=Dragging.None)DragMove(mouse);
        else {
            if(!chosen)box=Suggest(mouse);
            TrackTip(mouse);CursorAt(mouse);
        }
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e){
        if(scrolling){
            hoverTimer.Stop();hoverButton=null;hoverReady=false;mouse=new Point(-1,-1);
            Invalidate(tools);Invalidate(scrollLayout.Hint);if(!preview.IsEmpty)Invalidate(preview);
        }
        base.OnMouseLeave(e);
    }
    protected override void WndProc(ref Message m){
        if(Native.OtherButtonUp(m.Msg,dragButton))return;
        base.WndProc(ref m);
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if(drag==Dragging.None||working||e.Button!=dragButton)return;
        mouse=e.Location;DragMove(mouse);
        if(drag==Dragging.Choose){
            if(box.Width<2||box.Height<2)box=live?Suggest(down):full;
            chosen=true;
        }else if(drag==Dragging.Resize &&(box.Width<2||box.Height<2))box=before;
        else if(drag==Dragging.Draw){
            if(BoxHandles(draft)?draft.A.X!=draft.B.X&&draft.A.Y!=draft.B.Y:draft.A!=draft.B||draft.Path.Count>0||current==Tool.Face||current==Tool.Step){
                layers.Change(draft);
                if(Adjustable(draft))marked=layers.Items.Count-1;
            }
        }else if(drag==Dragging.Mark){
            if(mouse!=down)layers.Change(draft,marked);else layers.Render();
        }
        draft=null;drag=Dragging.None;dragButton=MouseButtons.None;Capture=false;toolOrigin=mouse;
        LayoutBar();CursorAt(mouse);Invalidate();AutoTranslate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e) {
        base.OnMouseCaptureChanged(e);
        if(!Capture&&drag!=Dragging.None)CancelDrag();
    }
    void CancelDrag(){
        if(drag==Dragging.Mark)layers.Render();
        if(drag==Dragging.Choose)chosen=chosenBeforeDrag;
        box=before;drag=Dragging.None;dragButton=MouseButtons.None;draft=null;Capture=false;marked=-1;LayoutBar();Invalidate();
    }
    void ConstrainOrigin(){
        int x=(int)Math.Round(zoom*full.Width),y=(int)Math.Round(zoom*full.Height);
        origin.X=Art.Clamp(origin.X,D(18)-x,Width-D(18));origin.Y=Art.Clamp(origin.Y,D(18)-y,Height-D(18));
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        if(scrolling){
            // If inactive-window scrolling is off, Windows sends the wheel to the focused overlay.
            if(box.Contains(e.Location)){
                Point point=PointToScreen(e.Location);
                IntPtr wnd=Native.WindowFromPoint(point);
                if(wnd!=IntPtr.Zero&&wnd!=Handle)
                    Native.PostMessage(wnd,0x020A,(IntPtr)(e.Delta<<16),(IntPtr)((point.X&65535)|(point.Y<<16)));
            }
            return;
        }
        if(facesExpanded&&palette.Contains(e.Location)){ScrollFaces(e.Delta>0?-1:1);return;}
        if(live||working||drag!=Dragging.None||editor!=null)return;
        if((ModifierKeys&Keys.Control)==0&&full.Height*zoom>Height-D(155)){
            origin.Y=Art.Clamp(origin.Y+e.Delta,Height-D(139)-(int)(full.Height*zoom),D(50));
        }else{
            float z=Math.Max(.01f,Math.Min(8,zoom*(e.Delta>0?1.25f:.8f)));
            origin=new Point(e.X-(int)((e.X-origin.X)*z/zoom),e.Y-(int)((e.Y-origin.Y)*z/zoom));zoom=z;
        }
        ConstrainOrigin();LayoutBar();Invalidate();
    }
    protected override void Dispose(bool disposing){
        if(disposing){progress.Dispose();scrollTimer.Dispose();DrainScroll(false);if(stitch!=null)stitch.Dispose();
            if(scrollFrame!=null)scrollFrame.Dispose();
            if(previewImage!=null)previewImage.Dispose();
            if(translated!=null)translated.Dispose();layers.Dispose();noticeTimer.Dispose();hoverTimer.Dispose();}
        base.Dispose(disposing);
    }
}
}
