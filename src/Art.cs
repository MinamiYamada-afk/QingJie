using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace QingJie {
internal enum Tool {
    Move, Box, Oval, Face, Arrow, Pen, Mosaic, Text, Step, Highlight, AutoMask,
    Undo, Redo, Long, Ocr, Qr, Pin, Save, More, Cancel, Ok,
    Capture, Folder, Paste, Settings, Clock, Info, Close, Min, Back, Tick, Drop, Color,
    Full, Trash, Line, Crop, Up, Down, Translate, Original, CopyText, Edit,
    Previous, Next, ZoomIn, ZoomOut, ActualSize, Rotate, Maximize, Restore, Extract
}
// Only dispose fonts allocated here. Inherited and system fonts belong to WinForms.
internal sealed class ControlFont {
    readonly Control owner;
    Font owned;
    internal ControlFont(Control control){
        owner=control;
        owner.Disposed+=delegate{if(owned!=null){owned.Dispose();owned=null;}};
    }
    internal void Set(float pixels,bool bold=false){
        if(owned!=null&&owned.Size==pixels&&owned.Bold==bold)return;
        Font previous=owned;
        Font next=Art.Font(pixels,bold);
        try{owner.Font=next;}
        catch{next.Dispose();throw;}
        owned=next;
        if(previous!=null)previous.Dispose();
    }
}
internal static class Art {
    internal static readonly Color Ink = Color.FromArgb(38,38,38), Muted = Color.FromArgb(102,102,102),
        Accent = Color.FromArgb(7,181,91), Bright = Color.FromArgb(7,193,96),
        Pale = Color.FromArgb(232,248,239), Border = Color.FromArgb(230,230,230),
        Surface = Color.FromArgb(246,246,246), Red = Color.FromArgb(240,72,69);
    internal static int Clamp(int n,int a,int b) { return Math.Max(a,Math.Min(b,n)); }
    internal static float Scale() { try { return Math.Max(1f,NativeDpi()/96f); } catch { return 1; } }
    internal static float Scale(Point point){
        uint dpi=Native.MonitorDpi(point);
        return dpi>0?dpi/96f:Scale();
    }
    internal static float WindowScale(Control c){
        if(c.IsHandleCreated){
            try{
                uint dpi=Native.GetDpiForWindow(c.Handle);
                if(dpi>0)return dpi/96f;
            }catch(EntryPointNotFoundException){}
        }
        return Scale(Cursor.Position);
    }
    internal static float Scale(Control c){
        PanelForm panel=c.FindForm() as PanelForm;
        return panel!=null?panel.U:WindowScale(c);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetDpiForSystem")] static extern uint NativeDpi();
    internal static Font Font(float n, bool bold=false) { return new Font("Microsoft YaHei UI",n,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel); }
    internal static GraphicsPath Rounded(RectangleF r,float radius) {
        float d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
        GraphicsPath p=new GraphicsPath();
        if (d<=1) {p.AddRectangle(r);return p;}
        p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90);
        p.CloseFigure();return p;
    }
    internal static void Fill(Graphics g,RectangleF r,float radius,Color c) {
        using(GraphicsPath p=Rounded(r,radius)) using(Brush b=new SolidBrush(c)) g.FillPath(b,p);
    }
    internal static void Stroke(Graphics g,RectangleF r,float radius,Color c,float w=1) {
        using(GraphicsPath p=Rounded(r,radius)) using(Pen pen=new Pen(c,w)) g.DrawPath(pen,p);
    }
    internal static void Label(Graphics g,string s,RectangleF r,float size,Color c,bool bold=false,StringAlignment align=StringAlignment.Center) {
        using(Font f=Font(size,bold)) using(Brush b=new SolidBrush(c)) using(StringFormat sf=new StringFormat()) {
            sf.Alignment=align; sf.LineAlignment=StringAlignment.Center; sf.Trimming=StringTrimming.EllipsisCharacter;
            sf.FormatFlags=StringFormatFlags.NoWrap;
            g.DrawString(s,f,b,r,sf);
        }
    }
    internal static void Quality(Graphics g) {
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
    }
    internal static Rectangle ProgressArea(Rectangle area,float u){
        int side=(int)(112*u);
        return new Rectangle(area.X+(area.Width-side)/2,area.Y+(area.Height-side)/2,side,side);
    }
    internal static void Progress(Graphics g,Rectangle area,float u,string caption){
        Rectangle r=ProgressArea(area,u);
        Quality(g);Fill(g,r,8*u,Color.FromArgb(211,26,26,28));
        RectangleF ring=new RectangleF(r.X+36*u,r.Y+18*u,40*u,40*u);
        using(Pen p=new Pen(Color.FromArgb(95,255,255,255),3.5f*u)){
            g.DrawEllipse(p,ring);p.Color=Color.White;p.StartCap=p.EndCap=LineCap.Round;
            g.DrawArc(p,ring,(Environment.TickCount&0x7fffffff)%960*360/960,105);
        }
        Label(g,caption,new RectangleF(r.X,r.Y+66*u,r.Width,32*u),14*u,Color.White);
    }
    // Use the same size-specific artwork as Explorer. Keep the decoded icons
    // for the life of the application instead of reopening the ICO on repaint.
    static readonly System.Collections.Generic.Dictionary<int,Icon> logos=new System.Collections.Generic.Dictionary<int,Icon>();
    internal static Icon BrandIcon(int size) {
        size=Clamp(size,16,128);
        lock(logos){
            Icon icon;
            if(!logos.TryGetValue(size,out icon)){
                using(var stream=typeof(Art).Assembly.GetManifestResourceStream("QingJie.ico"))
                    icon=new Icon(stream,size,size);
                logos.Add(size,icon);
            }
            return icon;
        }
    }
    internal static void DisposeBrandIcons(){
        lock(logos){
            foreach(Icon icon in logos.Values)icon.Dispose();
            logos.Clear();
        }
    }
    internal static void Logo(Graphics g,RectangleF r) {
        Rectangle target=Rectangle.Round(r);
        g.DrawIcon(BrandIcon(target.Width),target);
    }
    static void Lines(Graphics g,Pen p,params float[] xy) {
        PointF[] pts=new PointF[xy.Length/2]; for(int i=0;i<pts.Length;i++)pts[i]=new PointF(xy[2*i],xy[2*i+1]);
        g.DrawLines(p,pts);
    }
    internal static void Icon(Graphics g,Tool t,RectangleF r,Color c,float weight=1.85f) {
        GraphicsState state=g.Save(); g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.None;
        g.TranslateTransform(r.X,r.Y); g.ScaleTransform(r.Width/24,r.Height/24);
        using(Pen p=new Pen(c,weight)) using(Brush b=new SolidBrush(c)) {
            p.StartCap=p.EndCap=LineCap.Round; p.LineJoin=LineJoin.Round;
            switch(t) {
            case Tool.Translate:
                // The two glyphs are strokes, so small icons do not depend on font hinting.
                using(Pen thin=new Pen(c,weight*.76f)){
                    thin.StartCap=thin.EndCap=LineCap.Round;thin.LineJoin=LineJoin.Round;
                    using(GraphicsPath tile=Rounded(new RectangleF(9.5f,2.5f,12,12),1.6f))g.DrawPath(thin,tile);
                    Lines(g,thin,13,11.5f,15.5f,5.5f,18,11.5f);Lines(g,thin,14,9.6f,17,9.6f);
                    using(GraphicsPath tile=Rounded(new RectangleF(2.5f,9.5f,12,12),1.6f)){
                        using(Brush fill=new SolidBrush(Color.White))g.FillPath(fill,tile);
                        g.DrawPath(thin,tile);
                    }
                    Lines(g,thin,8.5f,12,8.5f,13.4f);Lines(g,thin,5,13.6f,12,13.6f);
                    g.DrawBezier(thin,6.6f,14,7,16,9.1f,18,11.6f,18.8f);
                    g.DrawBezier(thin,10.6f,14,10,16.3f,8,18.1f,5.5f,18.8f);
                }break;
            case Tool.Edit:
                Lines(g,p,11,4,4,4,4,20,20,20,20,13);
                Lines(g,p,9,15,10,11,18,3,21,6,13,14,9,15);break;
            case Tool.CopyText:
                g.DrawRectangle(p,8,8,13,13);Lines(g,p,4,16,3,16,3,3,16,3,16,4);break;
            case Tool.Capture:
                Lines(g,p,3,8,3,3,8,3);Lines(g,p,16,3,21,3,21,8);Lines(g,p,3,16,3,21,8,21);Lines(g,p,16,21,21,21,21,16);
                Lines(g,p,8,12,16,12); Lines(g,p,12,8,12,16);break;
            case Tool.Box: g.DrawRectangle(p,4,4,16,16);break;
            case Tool.Oval: g.DrawEllipse(p,3,3,18,18);break;
            case Tool.Move: Lines(g,p,4,3,20,13,13,14,10,21,4,3);break;
            case Tool.Arrow: Lines(g,p,5,19,19,5); Lines(g,p,10,5,19,5,19,14);break;
            case Tool.Face:
                g.DrawEllipse(p,3,3,18,18);g.FillEllipse(b,8,8,2.2f,2.6f);g.FillEllipse(b,13.8f,8,2.2f,2.6f);
                g.DrawArc(p,7.4f,9.2f,9.2f,7.5f,10,160);Lines(g,p,7.6f,13.4f,16.4f,13.4f);break;
            case Tool.Highlight:
                Lines(g,p,8,13,16,3,21,8,12,17,8,13,4,17,8,20,12,17);Lines(g,p,2,22,15,22);break;
            case Tool.Pen:
                Lines(g,p,4,20,5.5f,15,17,3.5f,20.5f,7,9,18.5f,4,20);Lines(g,p,14,6.5f,17.5f,10);break;
            case Tool.Mosaic:
                using(GraphicsPath tile=Rounded(new RectangleF(4,4,16,16),1.4f))g.DrawPath(p,tile);
                g.SmoothingMode=SmoothingMode.None;
                for(int y=0;y<5;y++)for(int x=0;x<5;x++)if((x+y)%2==0)g.FillRectangle(b,7+2*x,7+2*y,2,2);
                break;
            case Tool.Text:
                using(GraphicsPath tile=Rounded(new RectangleF(4,4,16,16),1.4f))g.DrawPath(p,tile);
                Lines(g,p,8,8.2f,16,8.2f);Lines(g,p,12,8.2f,12,16.3f);break;
            case Tool.Step: g.DrawEllipse(p,2,2,20,20); Lines(g,p,9,9,12,7,12,17);Lines(g,p,9,17,15,17);break;
            case Tool.AutoMask:
                Lines(g,p,12,2,20,5,20,12,18,17,12,22,6,17,4,12,4,5,12,2);
                g.FillRectangle(b,8,8,4,4);g.FillRectangle(b,12,12,4,4);break;
            case Tool.Undo: case Tool.Redo:
                if(t==Tool.Redo){g.TranslateTransform(24,0);g.ScaleTransform(-1,1);}
                Lines(g,p,9,4,3,10,9,16);Lines(g,p,3,10,13,10);g.DrawBezier(p,13,10,19,10,21,13,21,19);break;
            case Tool.Long:
                Lines(g,p,5,6,5,3,19,3,19,6);Lines(g,p,5,18,5,21,19,21,19,18);
                Lines(g,p,5,9,5,10);Lines(g,p,5,14,5,15);Lines(g,p,19,9,19,10);Lines(g,p,19,14,19,15);
                Lines(g,p,12,6.5f,12,17.5f);Lines(g,p,9.3f,9.2f,12,6.5f,14.7f,9.2f);
                Lines(g,p,9.3f,14.8f,12,17.5f,14.7f,14.8f);break;
            case Tool.Previous: case Tool.Next:
                if(t==Tool.Next){g.TranslateTransform(24,0);g.ScaleTransform(-1,1);}
                Lines(g,p,11,6,5,12,11,18);Lines(g,p,5,12,19,12);break;
            case Tool.ZoomIn: case Tool.ZoomOut:
                g.DrawEllipse(p,4,3,14,14);Lines(g,p,16,15,20.5f,20);
                Lines(g,p,8,10,14,10);if(t==Tool.ZoomIn)Lines(g,p,11,7,11,13);break;
            case Tool.ActualSize:
                g.DrawRectangle(p,1,3,22,18);Lines(g,p,7,9,7,15);Lines(g,p,17,9,17,15);
                g.FillEllipse(b,11,9,1.6f,1.6f);g.FillEllipse(b,11,13,1.6f,1.6f);break;
            case Tool.Rotate:
                g.DrawRectangle(p,6,9,16,10);g.DrawArc(p,1,3,12,12,180,90);
                Lines(g,p,7,3,11,3);Lines(g,p,9,1,11,3,9,5);break;
            case Tool.Maximize:g.DrawRectangle(p,5,5,14,14);break;
            case Tool.Restore:g.DrawRectangle(p,4,8,12,12);Lines(g,p,8,8,8,4,20,4,20,16,16,16);break;
            case Tool.Extract:
            case Tool.Ocr:
                Lines(g,p,3.5f,8,3.5f,3.5f,8,3.5f);Lines(g,p,16,3.5f,20.5f,3.5f,20.5f,8);
                Lines(g,p,3.5f,16,3.5f,20.5f,8,20.5f);Lines(g,p,16,20.5f,20.5f,20.5f,20.5f,16);
                if(t==Tool.Extract){
                    Lines(g,p,12,6.5f,12,8.2f);Lines(g,p,6.8f,9,17.2f,9);
                    g.DrawBezier(p,9,9,10,13,13,15.5f,17,17);g.DrawBezier(p,15,9,14,13,11,15.5f,7,17);break;
                }
                Lines(g,p,8,17,12,7,16,17);Lines(g,p,9.5f,13.7f,14.5f,13.7f);break;
            case Tool.Qr:
                g.DrawRectangle(p,3,3,6,6);g.DrawRectangle(p,15,3,6,6);g.DrawRectangle(p,3,15,6,6);
                Lines(g,p,14,15,14,13,17,13,17,17,21,17,21,21);Lines(g,p,14,19,14,21,17,21);g.FillRectangle(b,20,12,2,2);break;
            case Tool.Pin:
                Lines(g,p,6,3,18,3,16,5,16,9,19,15,5,15,8,9,8,5,6,3);Lines(g,p,12,15,12,22);break;
            case Tool.Save: Lines(g,p,12,2,12,15);Lines(g,p,8,11,12,15,16,11);Lines(g,p,7,7,4,7,4,21,20,21,20,7,17,7);break;
            case Tool.More: for(int i=0;i<3;i++) g.FillEllipse(b,3+i*7,10.1f,3.8f,3.8f);break;
            case Tool.Close:case Tool.Cancel: Lines(g,p,5,5,19,19);Lines(g,p,19,5,5,19);break;
            case Tool.Min: Lines(g,p,5,12,19,12);break;
            case Tool.Ok: case Tool.Tick: Lines(g,p,3,12,9,18,21,5);break;
            case Tool.Drop: case Tool.Down: Lines(g,p,6,9,12,15,18,9);break;
            case Tool.Up: Lines(g,p,6,15,12,9,18,15);break;
            case Tool.Back: Lines(g,p,14,5,7,12,14,19);break;
            case Tool.Folder: Lines(g,p,2,6,2,20,22,20,22,7,12,7,10,4,2,4,2,6);Lines(g,p,2,10,22,10);break;
            case Tool.Paste: Lines(g,p,7,5,4,5,4,21,20,21,20,5,17,5);g.DrawRectangle(p,8,3,8,4);Lines(g,p,8,12,16,12);Lines(g,p,8,16,14,16);break;
            case Tool.Clock: g.DrawEllipse(p,2.5f,2.5f,19,19); Lines(g,p,12,6,12,12,16,14);break;
            case Tool.Settings:
                Lines(g,p,3,7,6,7);g.DrawEllipse(p,6,4,6,6);Lines(g,p,12,7,21,7);Lines(g,p,3,17,12,17);
                g.DrawEllipse(p,12,14,6,6);Lines(g,p,18,17,21,17);break;
            case Tool.Info: g.DrawEllipse(p,2,2,20,20); Lines(g,p,12,11,12,17);g.FillEllipse(b,10.6f,6,2.8f,2.8f);break;
            case Tool.Full: g.DrawRectangle(p,2,4,20,14);Lines(g,p,12,18,12,21);Lines(g,p,8,21,16,21);break;
            case Tool.Trash: Lines(g,p,3,6,21,6);Lines(g,p,9,3,15,3);Lines(g,p,6,7,7,21,17,21,18,7);break;
            case Tool.Line: Lines(g,p,3,21,21,3);break;
            case Tool.Crop: Lines(g,p,6,2,6,18,22,18);Lines(g,p,2,6,18,6,18,22);break;
            case Tool.Color: g.DrawEllipse(p,3,3,18,18);break;
            }
        } g.Restore(state);
    }
}
}
