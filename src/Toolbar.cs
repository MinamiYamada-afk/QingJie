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
        if(t==Tool.Undo)return translation==null&&(layers.CanUndo||editor!=null);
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
        int count=toolsList.Length-(live?0:1),pad=D(4),gap=D(22),h=D(40),inset=D(13);
        int btn=Math.Min(D(44),Math.Max(12,(monitor.Width-4*gap-2*inset)/count));
        int tw=2*inset+btn*count+2*gap;
        int x=Art.Clamp(a.Right-tw,monitor.Left+gap,monitor.Right-gap-tw);
        bool above=a.Bottom+h+D(68)>monitor.Bottom&&a.Top>monitor.Top+h+D(68);
        int y=above?a.Top-h-D(14):a.Bottom+D(14);
        y=Art.Clamp(y,monitor.Top+gap,monitor.Bottom-gap-h-(above?0:D(51)));
        tools=new Rectangle(x,y,tw,h);
        int left=x+inset,center=tools.Left+tools.Width/2;
        for(int i=0;i<toolsList.Length;i++) {
            Tool t=toolsList[i];
            if(SplitAt(i)){separators.Add(left+gap/2);left+=gap;}
            if(!live&&t==Tool.Long)continue;
            Rectangle slot=new Rectangle(left,y+pad,btn,h-2*pad);
            if(current==t)center=slot.X+btn/2;
            string hint=descriptions[i];
            if(translation!=null&&t==Tool.Translate)hint=(originalShown?"显示译文":"显示原文")+"  空格";
            buttons.Add(new ButtonZone{Rect=slot,Tool=t,Title=hint,Disabled=!CanUse(t)});
            left+=btn;
        }
        if(!HasPalette)return;
        if(current==Tool.Face){LayoutFaces(monitor,center);return;}
        if(current==Tool.Box||current==Tool.Oval){ShapePalette(monitor,center,above);return;}
        gap=D(14);
        string[] styles=Styles();
        bool mosaic=current==Tool.Mosaic;
        int content=3*D(27)+gap+(mosaic?D(77):9*D(25))+styles.Length*D(45)+(styles.Length>0&&!mosaic?gap:0);
        int pw=content+2*pad,ph=D(42);
        int px=Art.Clamp(center-pw/2,monitor.Left+gap,monitor.Right-pw-gap);
        int py=above?tools.Top-pad-ph:tools.Bottom+pad;
        palette=new Rectangle(px,py,pw,ph);
        left=px+pad;
        for(int i=0;i<3;i++){
            buttons.Add(new ButtonZone{Group=1,Rect=new Rectangle(left,py,D(27),ph),Value=i,Title=new[]{"小","中","大"}[i]});left+=D(27);
        }
        left+=gap;
        if(!mosaic) {
            for(int i=0;i<=colors.Length;i++){
                buttons.Add(new ButtonZone{Group=2,Rect=new Rectangle(left,py,D(25),ph),Value=i,Title=i<colors.Length?"#"+(colors[i].ToArgb()&0xFFFFFF).ToString("X6"):"自定义颜色"});left+=D(25);
            }
        }
        if(!mosaic)left+=gap;
        for(int i=0;i<styles.Length;i++){
            buttons.Add(new ButtonZone{Group=4,Rect=new Rectangle(left,py,D(45),ph),Title=styles[i],Value=i});left+=D(45);
        }
        if(mosaic)buttons.Add(new ButtonZone{Group=9,Rect=new Rectangle(left,py,D(77),ph),Title="一键打码"});
    }
    static readonly int[] quickColors={4,3,2,6,7,0};
    void ShapePalette(Rectangle monitor,int center,bool above){
        int w=D(292),h=D(36);
        int x=Art.Clamp(center-w/2,monitor.Left+D(5),monitor.Right-D(5)-w);
        int y=above?tools.Top-D(6)-h:tools.Bottom+D(6);
        palette=new Rectangle(x,y,w,h);
        for(int i=0;i<3;i++)buttons.Add(new ButtonZone{Group=1,Rect=new Rectangle(x+D(10+22*i),y,D(22),h),Value=i,Title=new[]{"细线","中线","粗线"}[i]});
        for(int i=0;i<quickColors.Length;i++){
            int id=quickColors[i];
            buttons.Add(new ButtonZone{Group=2,Rect=new Rectangle(x+D(76+i*30),y,D(30),h),Value=id,Title="#"+(colors[id].ToArgb()&0xffffff).ToString("X6")});
        }
        buttons.Add(new ButtonZone{Group=8,Rect=new Rectangle(x+D(256),y,D(32),h),Title="填充与更多颜色"});
    }
    void ShapeOptions(ButtonZone z){
        Popup m=new Popup();
        m.Command(Mode==0?"填充图形":"改为空心",delegate{Mode=Mode==0?1:0;RestyleMarked();Invalidate();},glyph:current);
        m.Divide();
        m.Command("橙色",delegate{colorIndex=1;RestyleMarked();Invalidate();},glyph:Tool.Color);
        m.Command("紫色",delegate{colorIndex=5;RestyleMarked();Invalidate();},glyph:Tool.Color);
        m.Command("自定义颜色",delegate{Press(new ButtonZone{Group=2,Value=colors.Length});},glyph:Tool.Color);
        m.OpenAt(this,z.Rect);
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
        for(int i=5;i>=1;i--){
            Rectangle shadow=r;shadow.Offset(0,D(2));shadow.Inflate(D(i),D(i));
            Art.Fill(g,shadow,D(7+i),Color.FromArgb(14-i*2,12,20,25));
        }
        Art.Fill(g,r,D(7),Color.White);Art.Stroke(g,r,D(7),Color.FromArgb(228,230,231),units);
    }
    void DrawToolbar(Graphics g){
        if(tools.IsEmpty)return;
        Art.Quality(g);Panel(g,tools);Panel(g,palette);
        if(!palette.IsEmpty){
            ButtonZone slot=buttons.Find(b=>b.Group==0&&b.Tool==current);
            if(slot!=null){
                bool below=palette.Top>tools.Top;int dir=below?1:-1;
                int x=Art.Clamp(slot.Rect.X+slot.Rect.Width/2,palette.Left+D(12),palette.Right-D(12));
                int y=below?palette.Top+1:palette.Bottom-1;
                g.FillPolygon(Brushes.White,new[]{new Point(x-D(8),y),new Point(x,y-dir*D(8)),new Point(x+D(8),y)});
            }
        }
        foreach(int sep in separators)using(Brush line=new SolidBrush(Art.Border))
            g.FillRectangle(line,sep,tools.Top+D(11),Math.Max(1,D(1)),tools.Height-D(22));
        foreach(ButtonZone z in buttons) {
            Rectangle b=z.Rect;
            bool hot=b.Contains(mouse)&&!z.Disabled;
            int cx=b.Left+b.Width/2,cy=b.Top+b.Height/2;
            if(z.Group==0){
                bool selected=z.Tool==current&&current!=Tool.Move||z.Tool==Tool.Move&&hot||
                    z.Tool==Tool.Translate&&TranslatedVisible||working&&runningTool==z.Tool;
                Rectangle rect=b;rect.Inflate(-D(3),0);
                if(selected&&current==z.Tool&&current!=Tool.Move)Art.Fill(g,new Rectangle(cx-D(13),cy-D(13),D(26),D(26)),D(4),Art.Border);
                if(hot&&!selected&&!working)Art.Fill(g,rect,D(5),Color.FromArgb(241,242,243));
                int n=Math.Min(D(24),b.Width-D(4));
                Color c=z.Disabled?Color.FromArgb(192,196,199):z.Tool==Tool.Cancel?Art.Red:z.Tool==Tool.Ok||selected?Art.Bright:Color.FromArgb(35,35,35);
                Art.Icon(g,z.Tool,new RectangleF(cx-n/2f,cy-n/2f,n,n),c,z.Tool==Tool.Ok?1.8f:z.Tool==Tool.Cancel?1.6f:1.32f);
            }else if(z.Group==9){
                if(hot)Art.Fill(g,new Rectangle(b.X,cy-D(14),b.Width,D(28)),D(5),Art.Pale);
                Art.Label(g,z.Title,b,D(13),Art.Accent);
            }else if(z.Group==8){
                Art.Icon(g,Tool.More,new Rectangle(cx-D(9),cy-D(9),D(18),D(18)),Array.IndexOf(quickColors,colorIndex)<0?Chosen:Art.Muted);
            }else if(z.Group>=5||z.Group==3){PaintFaceButton(g,z,hot);}
            else if(z.Group==1){
                int n=D(5+z.Value*3);
                if(hot)Art.Fill(g,new Rectangle(cx-D(12),cy-D(12),D(24),D(24)),D(5),Art.Pale);
                using(Brush brush=new SolidBrush(widthIndex==z.Value?Art.Accent:Art.Muted))g.FillEllipse(brush,cx-n/2f,cy-n/2f,n,n);
            }else if(z.Group==2) {
                bool other=z.Value==colors.Length;
                Color c=other?custom:colors[z.Value];
                if(current==Tool.Box||current==Tool.Oval){
                    if(hot||colorIndex==z.Value)Art.Fill(g,new Rectangle(cx-D(14),cy-D(14),D(28),D(28)),D(4),Art.Border);
                    Rectangle tile=new Rectangle(cx-D(10),cy-D(10),D(20),D(20));
                    Art.Fill(g,tile,D(2),c);
                    if(c==Color.White)Art.Stroke(g,tile,D(2),Color.LightGray);
                    continue;
                }
                int n=D(16);
                if(hot||z.Value==colorIndex)using(Pen p=new Pen(Art.Accent,D(1.6f)))g.DrawEllipse(p,cx-D(11),cy-D(11),D(22),D(22));
                using(Brush brush=new SolidBrush(c))g.FillEllipse(brush,cx-n/2,cy-n/2,n,n);
                if(c.GetBrightness()>.9)g.DrawEllipse(Pens.Silver,cx-n/2,cy-n/2,n,n);
                if(other)Art.Label(g,"+",b,D(13),c.GetBrightness()>.8?Art.Ink:Color.White,true);
            }else {
                bool on=Mode==z.Value;
                if(on||hot)Art.Fill(g,new Rectangle(b.X+D(1),cy-D(14),b.Width-D(2),D(28)),D(6),on?Art.Pale:Art.Surface);
                Art.Label(g,z.Title,b,D(13),on?Art.Accent:Art.Ink,on);
            }
        }
        if(!scrolling&&hoverReady&&hoverButton!=null&&!hoverButton.Disabled&&hoverButton.Rect.Contains(mouse)){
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
        facesExpanded=false;
        if(current==Tool.Face){OpenFaces();return;}
        LayoutBar();Invalidate();
    }
    void Press(ButtonZone zone){
        if(zone==null||zone.Disabled)return;
        hoverTimer.Stop();hoverReady=false;hoverButton=null;
        if(zone.Group==0){Do(zone.Tool);return;}
        if(zone.Group==9){Do(Tool.AutoMask);return;}
        if(zone.Group==8){ShapeOptions(zone);return;}
        if(zone.Group>=5||zone.Group==3){ChooseFace(zone);return;}
        if(zone.Group==1)widthIndex=zone.Value;
        else if(zone.Group==2) {
            if(zone.Value==colors.Length){
                using(ColorDialog c=new ColorDialog{FullOpen=true,Color=custom}){
                    if(c.ShowDialog(this)!=DialogResult.OK)return;custom=c.Color;
                }
            }
            colorIndex=zone.Value;
        }else Mode=zone.Value;
        RestyleMarked();
        if(editor!=null){StyleEditor();editor.Focus();}
        Invalidate();
    }
}
}
