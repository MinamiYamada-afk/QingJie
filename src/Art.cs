using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace QingJie {
internal enum Tool {
    Move, Box, Oval, Face, Arrow, Pen, Mosaic, Text, Step, Highlight, AutoMask,
    Undo, Redo, Long, Ocr, Qr, Pin, Save, More, Cancel, Ok, Star, Share,
    Capture, Folder, Paste, Settings, Clock, Info, Close, Min, Back, Tick, Drop, Color,
    Full, Trash, Line, Crop, Up, Down, Translate, Original, CopyText, Edit
}
internal static class Art {
    internal static readonly Color Ink = Color.FromArgb(38,38,38), Muted = Color.FromArgb(102,102,102),
        Accent = Color.FromArgb(7,181,91), Bright = Color.FromArgb(7,193,96),
        Pale = Color.FromArgb(232,248,239), Border = Color.FromArgb(230,230,230),
        Surface = Color.FromArgb(246,246,246), Red = Color.FromArgb(240,72,69);
    internal static int Clamp(int n,int a,int b) { return Math.Max(a,Math.Min(b,n)); }
    internal static float Scale() { try { return Math.Max(1f,NativeDpi()/96f); } catch { return 1; } }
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
    internal static void Logo(Graphics g,RectangleF r) {
        GraphicsState s=g.Save(); Quality(g); g.TranslateTransform(r.X,r.Y);g.ScaleTransform(r.Width/64,r.Height/64);
        using(GraphicsPath p=Rounded(new RectangleF(0,0,64,64),16))
        using(Brush b=new LinearGradientBrush(new Rectangle(0,0,64,64),Color.FromArgb(23,194,147),Color.FromArgb(0,115,98),63f)) g.FillPath(b,p);
        using(Pen pen=new Pen(Color.White,4.7f)) {
            pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
            g.DrawLines(pen,new Point[]{new Point(12,22),new Point(12,14),new Point(23,14)});
            g.DrawLines(pen,new Point[]{new Point(42,14),new Point(52,14),new Point(52,24)});
            g.DrawLines(pen,new Point[]{new Point(12,40),new Point(12,50),new Point(22,50)});
            g.DrawLines(pen,new Point[]{new Point(42,50),new Point(52,50),new Point(52,40)});
        }
        g.FillPolygon(Brushes.White,new Point[]{new Point(18,41),new Point(29,26),new Point(36,35),new Point(41,30),new Point(48,41)});
        using(Brush sun=new SolidBrush(Color.FromArgb(224,255,149))) g.FillEllipse(sun,37,19,8,8);
        g.Restore(s);
    }
    static void Lines(Graphics g,Pen p,params int[] xy) {
        Point[] pts=new Point[xy.Length/2]; for(int i=0;i<pts.Length;i++)pts[i]=new Point(xy[2*i],xy[2*i+1]);
        g.DrawLines(p,pts);
    }
    internal static void Icon(Graphics g,Tool t,RectangleF r,Color c,float weight=1.85f) {
        GraphicsState state=g.Save(); g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(r.X,r.Y); g.ScaleTransform(r.Width/24,r.Height/24);
        using(Pen p=new Pen(c,weight)) using(Brush b=new SolidBrush(c)) {
            p.StartCap=p.EndCap=LineCap.Round; p.LineJoin=LineJoin.Round;
            switch(t) {
            case Tool.Translate:
                g.DrawRectangle(p,10,1.6f,12,13);g.FillRectangle(Brushes.White,2,9,13,13);g.DrawRectangle(p,2,9,13,13);
                using(Pen thin=new Pen(c,1.2f)){Lines(g,thin,13,8,16,4,19,11);Lines(g,thin,15,9,18,9);}
                Label(g,"文",new RectangleF(1,8,15,15),10.5f,c,true);break;
            case Tool.CopyText:
                g.DrawRectangle(p,8,8,13,13);Lines(g,p,4,16,3,16,3,3,16,3,16,4);break;
            case Tool.Capture:
                Lines(g,p,3,8,3,3,8,3);Lines(g,p,16,3,21,3,21,8);Lines(g,p,3,16,3,21,8,21);Lines(g,p,16,21,21,21,21,16);
                Lines(g,p,8,12,16,12); Lines(g,p,12,8,12,16);break;
            case Tool.Box: g.DrawRectangle(p,3.2f,3.2f,17.6f,17.6f);break;
            case Tool.Oval: g.DrawEllipse(p,2.2f,2.2f,19.6f,19.6f);break;
            case Tool.Move: Lines(g,p,4,3,20,13,13,14,10,21,4,3);break;
            case Tool.Arrow: Lines(g,p,4,20,20,4); Lines(g,p,10,5,20,4,19,14);break;
            case Tool.Face:
                g.DrawEllipse(p,2.5f,2.5f,19,19); g.FillEllipse(b,7.5f,8,2.5f,3);g.FillEllipse(b,14,8,2.5f,3);
                g.FillPie(b,6.5f,8,11,10,0,180);g.FillRectangle(Brushes.White,8,13,8,1.6f);break;
            case Tool.Highlight:
                Lines(g,p,8,13,16,3,21,8,12,17,8,13,4,17,8,20,12,17);Lines(g,p,2,22,15,22);break;
            case Tool.Pen:
                Lines(g,p,3,21,5,15,17,3,21,7,9,19,3,21); Lines(g,p,14,6,18,10);Lines(g,p,5,15,9,19);break;
            case Tool.Mosaic:
                for(int y=0;y<4;y++) for(int x=0;x<4;x++) if((x+y)%2==0)g.FillRectangle(b,6+x*3,6+y*3,3,3);
                g.DrawRectangle(p,3,3,18,18);break;
            case Tool.Text: g.DrawRectangle(p,3,3,18,18);Lines(g,p,7,9,7,7,17,7,17,9);Lines(g,p,12,7,12,17);break;
            case Tool.Step: g.DrawEllipse(p,2,2,20,20); Lines(g,p,9,9,12,7,12,17);Lines(g,p,9,17,15,17);break;
            case Tool.AutoMask:
                Lines(g,p,12,2,20,5,20,12,18,17,12,22,6,17,4,12,4,5,12,2);
                g.FillRectangle(b,8,8,4,4);g.FillRectangle(b,12,12,4,4);break;
            case Tool.Undo: case Tool.Redo:
                if(t==Tool.Redo){g.TranslateTransform(24,0);g.ScaleTransform(-1,1);}
                Lines(g,p,9,4,3,10,9,16);Lines(g,p,3,10,13,10);g.DrawBezier(p,13,10,19,10,21,13,21,19);break;
            case Tool.Long:
                Lines(g,p,5,7,5,3,19,3,19,7);Lines(g,p,5,17,5,21,19,21,19,17);
                Lines(g,p,12,7,12,17);Lines(g,p,9,10,12,7,15,10);Lines(g,p,9,14,12,17,15,14);break;
            case Tool.Ocr:
                Lines(g,p,3,8,3,3,8,3);Lines(g,p,16,3,21,3,21,8);Lines(g,p,3,16,3,21,8,21);Lines(g,p,16,21,21,21,21,16);
                Lines(g,p,8,17,12,7,16,17);Lines(g,p,10,14,14,14);break;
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
            case Tool.Star: Lines(g,p,12,2,15,8,22,9,17,14,18,21,12,18,6,21,7,14,2,9,9,8,12,2);break;
            case Tool.Share: Lines(g,p,13,3,21,10,13,17,13,13);g.DrawBezier(p,13,13,9,13,5,15,3,20);g.DrawBezier(p,3,20,3,12,6,8,13,7);Lines(g,p,13,7,13,3);break;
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
