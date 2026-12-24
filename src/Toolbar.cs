using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QingJie {
internal partial class Editor {
    internal sealed class ButtonZone {
        internal Rectangle Rect;
        internal Tool Tool;
        internal string Title;
        internal int Group,Value;
        internal bool Disabled;
    }
    internal List<ButtonZone> buttons=new List<ButtonZone>();
    Rectangle tools,palette;
    static readonly Tool[] shortcuts={Tool.Move,Tool.Box,Tool.Oval,Tool.Face,Tool.Arrow,Tool.Pen,Tool.Highlight,Tool.Mosaic,Tool.Text,Tool.Step};
    static readonly Tool[] toolsList={Tool.Box,Tool.Oval,Tool.Face,Tool.Arrow,Tool.Pen,Tool.Mosaic,Tool.Text,Tool.Translate,Tool.Ocr,Tool.Long,Tool.Undo,Tool.Save,Tool.Pin,Tool.More,Tool.Cancel,Tool.Ok};
    static readonly string[] descriptions={"矩形  R","椭圆  O","表情  E","箭头 / 直线  A","画笔  B","马赛克 / 遮挡  M","文字  T","截图翻译  Ctrl+Shift+T","提取文字  Ctrl+R","滚动截图  L","撤销  Ctrl+Z","保存图片  Ctrl+S","置顶在桌面  Ctrl+T","更多操作","取消  Esc","完成并复制  Enter"};
    static readonly string[] faceNames={"微笑","大笑","喜欢","墨镜","难过","调皮","爱心","对勾","叉号","星星"};
    static readonly Color[] colors={Color.FromArgb(242,67,64),Color.FromArgb(255,143,33),Color.FromArgb(255,218,48),Color.FromArgb(0,186,107),
        Color.FromArgb(41,139,246),Color.FromArgb(155,98,242),Color.FromArgb(30,37,40),Color.White};
    readonly int[] widths={2,4,7};
    readonly int[] modes=new int[64];
    int colorIndex,widthIndex=1;
    int otherColor,highlighterColor=2;
    Color custom=Color.FromArgb(196,58,153);
    Color Chosen {get{return colorIndex<colors.Length?colors[colorIndex]:custom;}}
    internal Tool current=Tool.Move;
    int Mode {get{return modes[(int)current];}set{modes[(int)current]=value;}}
    bool hoverReady;
    readonly Timer hoverTimer=new Timer{Interval=400};
    ButtonZone hoverButton;
    Point toolOrigin;
    bool HasPalette { get {return current!=Tool.Move;} }
    readonly List<int> separators=new List<int>();
    string[] Styles() {
        if(current==Tool.Box||current==Tool.Oval)return new[]{"空心","填充"};
        if(current==Tool.Mosaic)return new[]{"涂抹","框选","实黑"};
        if(current==Tool.Arrow)return new[]{"单向","双向","直线"};
        if(current==Tool.Text)return new[]{"常规","加粗","底色"};
        if(current==Tool.Pen||current==Tool.Highlight)return new[]{"自由","直线"};
        return new string[0];
    }
    Rectangle Monitor(Point p) {
        if(!live)return ClientRectangle;
        Rectangle monitor=Screen.FromPoint(new Point(desk.X+p.X,desk.Y+p.Y)).Bounds;
        monitor.Offset(-desk.X,-desk.Y);return Rectangle.Intersect(ClientRectangle,monitor);
    }
    bool SplitAt(int i) {return i==7||i==10;}
    bool CanUse(Tool t) {
        if(t==Tool.Undo)return layers.CanUndo||editor!=null;
        if(t==Tool.Redo)return layers.CanRedo;
        if(t==Tool.Long)return live;
        return true;
    }
    internal void LayoutBar(){
        buttons.Clear();separators.Clear();palette=tools=Rectangle.Empty;
        if(!chosen||box.Width<1||box.Height<1)return;
        Rectangle a=View(box);
        Rectangle monitor=Monitor(new Point(Art.Clamp(toolOrigin.X,0,ClientSize.Width-1),Art.Clamp(toolOrigin.Y,0,ClientSize.Height-1)));
        if(monitor.Width<300)monitor=ClientRectangle;
        if(translation!=null){LayoutTranslation(a,monitor);return;}
        int count=toolsList.Length-(live?0:1),pad=D(4),gap=D(14),h=D(36);
        int btn=Math.Min(D(36),Math.Max(16,(monitor.Width-2*gap-2*pad-2*gap)/count));
        int tw=2*pad+btn*count+2*gap;
        int x=Art.Clamp(a.Right-tw+2,monitor.Left+gap,monitor.Right-gap-tw);
        bool above=a.Bottom+h+D(68)>monitor.Bottom&&a.Top>monitor.Top+h+D(68);
        int y=above?a.Top-h-gap:a.Bottom+gap;
        y=Art.Clamp(y,monitor.Top+gap,monitor.Bottom-gap-h-(above?0:D(51)));
        tools=new Rectangle(x,y,tw,h);
        int left=x+pad,center=tools.Left+tools.Width/2;
        for(int i=0;i<toolsList.Length;i++) {
            Tool t=toolsList[i];
            if(SplitAt(i)){separators.Add(left+gap/2);left+=gap;}
            if(!live&&t==Tool.Long)continue;
            Rectangle slot=new Rectangle(left,y+pad,btn,h-2*pad);
            if(current==t)center=slot.X+btn/2;
            buttons.Add(new ButtonZone{Rect=slot,Tool=t,Title=descriptions[i],Disabled=!CanUse(t)});
            left+=btn;
        }
        if(!HasPalette)return;
        string[] styles=Styles();
        bool faces=current==Tool.Face,mosaic=current==Tool.Mosaic;
        int content=3*D(27)+gap+(faces?10*D(32):mosaic?0:9*D(25))+styles.Length*D(45)+(styles.Length>0?gap:0);
        int pw=content+2*pad,ph=D(42);
        int px=Art.Clamp(center-pw/2,monitor.Left+gap,monitor.Right-pw-gap);
        int py=above?tools.Top-pad-ph:tools.Bottom+pad;
        palette=new Rectangle(px,py,pw,ph);
        left=px+pad;
        for(int i=0;i<3;i++){
            buttons.Add(new ButtonZone{Group=1,Rect=new Rectangle(left,py,D(27),ph),Value=i,Title=new[]{"小","中","大"}[i]});left+=D(27);
        }
        left+=gap;
        if(faces){
            for(int i=0;i<faceNames.Length;i++){
                buttons.Add(new ButtonZone{Group=3,Rect=new Rectangle(left,py,D(32),ph),Value=i,Title=faceNames[i]});left+=D(32);
            }
        }else if(!mosaic) {
            for(int i=0;i<=colors.Length;i++){
                buttons.Add(new ButtonZone{Group=2,Rect=new Rectangle(left,py,D(25),ph),Value=i,Title=i<colors.Length?"#"+(colors[i].ToArgb()&0xFFFFFF).ToString("X6"):"自定义颜色"});left+=D(25);
            }
        }
        left+=gap;
        for(int i=0;i<styles.Length;i++){
            buttons.Add(new ButtonZone{Group=4,Rect=new Rectangle(left,py,D(45),ph),Title=styles[i],Value=i});left+=D(45);
        }
    }
    ButtonZone FindButton(Point at){
        foreach(ButtonZone b in buttons)if(b.Rect.Contains(at))return b;
        return null;
    }
    bool InBar(Point p){return tools.Contains(p)||palette.Contains(p);}
    void TrackTip(Point p) {
        ButtonZone b=FindButton(p);
        if(b!=hoverButton){
            hoverTimer.Stop();hoverButton=b;hoverReady=false;
            if(b!=null&&!b.Disabled)hoverTimer.Start();
        }
    }
    void Panel(Graphics g,Rectangle r) {
        if(r.IsEmpty)return;
        for(int i=3;i>=1;i--){
            Rectangle shadow=r;shadow.Offset(0,D(2));shadow.Inflate(D(i),D(i));
            Art.Fill(g,shadow,D(5+i),Color.FromArgb(i==1?17:8,10,10,10));
        }
        Art.Fill(g,r,D(5),Color.White);Art.Stroke(g,r,D(5),Art.Border);
    }
    void DrawToolbar(Graphics g){
        if(tools.IsEmpty)return;
        Art.Quality(g);Panel(g,tools);Panel(g,palette);
        foreach(int sep in separators)using(Pen p=new Pen(Art.Border))g.DrawLine(p,sep,tools.Top+D(10),sep,tools.Bottom-D(10));
        foreach(ButtonZone z in buttons) {
            Rectangle b=z.Rect;
            bool hot=b.Contains(mouse)&&!z.Disabled;
            int cx=b.Left+b.Width/2,cy=b.Top+b.Height/2;
            if(z.Group==0){
                bool selected=z.Tool==current && current!=Tool.Move||z.Tool==Tool.Move&&hot;
                Rectangle rect=b;rect.Inflate(-D(1),-D(1));
                if(hot||selected)Art.Fill(g,rect,D(4),Color.FromArgb(241,241,241));
                if(translation!=null&&DrawTranslationButton(g,z))continue;
                int n=Math.Min(D(19),b.Width-D(5));
                Color c=z.Disabled?Color.FromArgb(194,201,204):z.Tool==Tool.Cancel?Art.Red:z.Tool==Tool.Ok||selected?Art.Accent:Art.Ink;
                Art.Icon(g,z.Tool,new RectangleF(cx-n/2f,cy-n/2f,n,n),c,z.Tool==Tool.Ok?2.45f:z.Tool==Tool.Cancel?2.1f:1.7f);
            }else if(z.Group==1){
                int n=D(5+z.Value*3);
                if(widthIndex==z.Value||hot)Art.Fill(g,new Rectangle(cx-D(12),cy-D(12),D(24),D(24)),D(5),Art.Pale);
                using(Brush brush=new SolidBrush(widthIndex==z.Value?Art.Accent:Art.Muted))g.FillEllipse(brush,cx-n/2f,cy-n/2f,n,n);
            }else if(z.Group==2) {
                bool other=z.Value==colors.Length;
                Color c=other?custom:colors[z.Value];
                int n=D(16);
                if(hot||z.Value==colorIndex)using(Pen p=new Pen(Art.Accent,D(1.6f)))g.DrawEllipse(p,cx-D(11),cy-D(11),D(22),D(22));
                using(Brush brush=new SolidBrush(c))g.FillEllipse(brush,cx-n/2,cy-n/2,n,n);
                if(c.GetBrightness()>.9)g.DrawEllipse(Pens.Silver,cx-n/2,cy-n/2,n,n);
                if(other)Art.Label(g,"+",b,D(13),c.GetBrightness()>.8?Art.Ink:Color.White,true);
            }else {
                bool on=Mode==z.Value;
                if(on||hot)Art.Fill(g,new Rectangle(b.X+D(1),cy-D(14),b.Width-D(2),D(28)),D(6),on?Art.Pale:Art.Surface);
                if(z.Group==3)Mark.Face(g,new Rectangle(cx-D(11),cy-D(11),D(22),D(22)),z.Value);
                else Art.Label(g,z.Title,b,D(13),on?Art.Accent:Art.Ink,on);
            }
        }
        if(hoverReady&&hoverButton!=null&&!hoverButton.Disabled&&hoverButton.Rect.Contains(mouse)){
            Rectangle b=hoverButton.Rect;int w=D(24+hoverButton.Title.Length*10);
            Rectangle m=Monitor(mouse);
            int y=tools.Top-D(38);
            if(!palette.IsEmpty&&palette.Top<tools.Top)y=palette.Top-D(38);
            if(y<m.Top+D(5))y=Math.Max(tools.Bottom,palette.Bottom)+D(6);
            Badge(g,hoverButton.Title,new Rectangle(Art.Clamp(b.Left+b.Width/2-w/2,m.Left+4,m.Right-w-4),y,w,D(30)));
        }
    }
    void SelectTool(Tool t){
        CommitText();
        if(current==Tool.Highlight)highlighterColor=colorIndex;
        else otherColor=colorIndex;
        marked=-1;current=t;colorIndex=t==Tool.Highlight?highlighterColor:otherColor;
        LayoutBar();Invalidate();
    }
    void Press(ButtonZone zone){
        if(zone==null||zone.Disabled)return;
        hoverTimer.Stop();hoverReady=false;hoverButton=null;
        if(zone.Group==0){Do(zone.Tool);return;}
        if(zone.Group==1)widthIndex=zone.Value;
        else if(zone.Group==2) {
            if(zone.Value==colors.Length){
                using(ColorDialog c=new ColorDialog{FullOpen=true,Color=custom}){
                    if(c.ShowDialog(this)!=DialogResult.OK)return;custom=c.Color;
                }
            }
            colorIndex=zone.Value;
        }else Mode=zone.Value;
        if(editor!=null){StyleEditor();editor.Focus();}
        Invalidate();
    }
}
}
