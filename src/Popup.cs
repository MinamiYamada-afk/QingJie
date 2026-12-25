using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace QingJie {
// Use real menu items so keyboard navigation, focus and submenus behave like desktop menus.
internal sealed class Popup : ContextMenuStrip {
    readonly List<Popup> groups=new List<Popup>();
    readonly ControlFont menuFont;
    float units,anchorScale;
    int D(float n){return (int)Math.Round(n*units);}
    sealed class Entry : ToolStripMenuItem {
        internal Tool? Glyph;
        internal string Key;
    }
    sealed class PaintMenu : ToolStripProfessionalRenderer {
        readonly Popup menu;
        internal PaintMenu(Popup menu){this.menu=menu;RoundedEdges=false;}
        int D(float n){return menu.D(n);}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Color.White);}
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
            var state=e.Graphics.Save();
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Art.Stroke(e.Graphics,new Rectangle(0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1),D(8),Art.Border);
            e.Graphics.Restore(state);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            if(!e.Item.Selected||!e.Item.Enabled)return;
            // ToolStrip shares its drawing surface across rows. Isolate hover effects.
            var state=e.Graphics.Save();
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Art.Fill(e.Graphics,new Rectangle(D(4),1,e.Item.Width-D(8),e.Item.Height-2),D(5),Color.FromArgb(241,242,243));
            e.Graphics.Restore(state);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
            using(Pen p=new Pen(Color.FromArgb(236,236,236)))e.Graphics.DrawLine(p,D(12),e.Item.Height/2,e.Item.Width-D(12),e.Item.Height/2);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){}
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            Entry item=e.Item as Entry;
            if(item==null){base.OnRenderItemText(e);return;}
            Rectangle r=new Rectangle(D(16),0,item.Width-D(32),item.Height);
            Tool? glyph=item.Glyph;
            if(glyph.HasValue){
                Color tint=!item.Enabled?Color.Silver:glyph==Tool.Capture||glyph==Tool.Tick?Art.Bright:Art.Muted;
                Art.Icon(e.Graphics,glyph.Value,new RectangleF(r.X-1,(r.Height-D(18))/2,D(18),D(18)),tint,1.5f);
                r.X+=D(29);r.Width-=D(29);
            }
            var state=e.Graphics.Save();
            e.Graphics.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics,item.Text,item.Font,r,item.Enabled?Art.Ink:Color.Silver,flags);
            if(item.HasDropDownItems){
                e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(Pen p=new Pen(Art.Muted,menu.units*1.2f)){
                    int x=r.Right-D(3),y=r.Height/2;
                    e.Graphics.DrawLines(p,new[]{new Point(x-D(3),y-D(4)),new Point(x+D(1),y),new Point(x-D(3),y+D(4))});
                }
            }else if(!string.IsNullOrEmpty(item.Key)){
                using(Font f=Art.Font(D(12)))TextRenderer.DrawText(e.Graphics,item.Key,f,r,item.Enabled?Art.Muted:Color.Silver,flags|TextFormatFlags.Right);
            }
            e.Graphics.Restore(state);
        }
    }
    internal Popup(){
        menuFont=new ControlFont(this);BackColor=Color.White;ForeColor=Art.Ink;Cursor=Cursors.Default;
        ShowImageMargin=false;ShowCheckMargin=false;
        Renderer=new PaintMenu(this);DropShadowEnabled=true;
        ApplyScale(Art.Scale(Cursor.Position));
    }
    int RequiredWidth(Entry item){
        if(item==null||string.IsNullOrEmpty(item.Key))return D(236);
        Tool? glyph=item.Glyph;
        using(Font keyFont=Art.Font(D(12)))
            return D(glyph.HasValue?72:44)+TextRenderer.MeasureText(item.Text,Font).Width+TextRenderer.MeasureText(item.Key,keyFont).Width;
    }
    void ApplyScale(float scale){
        if(scale<=0||scale==units||IsDisposed||Disposing)return;
        SuspendLayout();
        try{
            units=scale;menuFont.Set(D(14));Padding=new Padding(0,D(6),0,D(6));
            int width=D(236);
            foreach(ToolStripItem item in Items)width=Math.Max(width,RequiredWidth(item as Entry));
            MinimumSize=new Size(width,0);
            foreach(ToolStripItem item in Items)item.Size=new Size(width,D(item is ToolStripSeparator?9:36));
            foreach(Popup group in groups)group.ApplyScale(scale);
        }finally{ResumeLayout(true);}
        Invalidate();
    }
    protected override void OnOpening(CancelEventArgs e){
        Point cursor=Cursor.Position;
        ApplyScale(anchorScale>0?anchorScale:
            SourceControl!=null&&!SourceControl.RectangleToScreen(SourceControl.ClientRectangle).Contains(cursor)
                ?Art.Scale(SourceControl):Art.Scale(cursor));
        base.OnOpening(e);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==Native.DpiChanged){
            ApplyScale((m.WParam.ToInt64()&0xffff)/96f);
            Rectangle suggested=Native.SuggestedBounds(m.LParam);
            if(!suggested.IsEmpty)Bounds=new Rectangle(suggested.Location,GetPreferredSize(Size.Empty));
            m.Result=IntPtr.Zero;return;
        }
        base.WndProc(ref m);
    }
    public override Size GetPreferredSize(Size proposedSize){
        Size size=base.GetPreferredSize(proposedSize);
        size.Width=Math.Max(MinimumSize.Width,size.Width);return size;
    }
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Native.Round(Handle,true);}
    internal ToolStripMenuItem Command(string label,Action run,string key=null,bool enabled=true,Tool? glyph=null){
        Entry item=new Entry{Text=label,AutoSize=false,Size=new Size(MinimumSize.Width,D(36)),Key=key,Glyph=glyph,
            Enabled=enabled,ShowShortcutKeys=false,Margin=Padding.Empty,Padding=Padding.Empty};
        if(run!=null)item.Click+=delegate{try{run();}catch(Exception ex){Images.Error(SourceControl,ex);}};
        Items.Add(item);
        int width=RequiredWidth(item);
        if(width>MinimumSize.Width){
            MinimumSize=new Size(width,0);
            foreach(ToolStripItem child in Items)child.Width=width;
        }
        return item;
    }
    internal Popup Group(string title,Tool glyph){
        var child=new Popup();child.ApplyScale(units);groups.Add(child);
        Command(title,null,glyph:glyph).DropDown=child;return child;
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            foreach(Popup group in groups)group.Dispose();
            groups.Clear();
        }
        base.Dispose(disposing);
    }
    internal void Divide(){Items.Add(new ToolStripSeparator{AutoSize=false,Size=new Size(MinimumSize.Width,D(9)),Margin=Padding.Empty});}
    internal void OpenAt(Control owner,Rectangle anchor,bool rightAlign=true){
        Closed+=delegate{if(owner.IsHandleCreated&&!owner.IsDisposed)owner.BeginInvoke(new Action(Dispose));else Dispose();};
        Rectangle area=Screen.FromRectangle(owner.RectangleToScreen(anchor)).WorkingArea;
        anchorScale=Art.Scale(new Point(area.Left,area.Top));
        ApplyScale(anchorScale);
        Size size=GetPreferredSize(Size.Empty);
        int offset=D(5);
        Point screen=owner.PointToScreen(new Point(rightAlign?anchor.Right-size.Width:anchor.Left,anchor.Bottom+offset));
        if(screen.Y+size.Height>area.Bottom)screen.Y-=size.Height+anchor.Height+2*offset;
        screen.X=Art.Clamp(screen.X,area.Left,area.Right-size.Width);screen.Y=Art.Clamp(screen.Y,area.Top,area.Bottom-size.Height);
        Show(owner,owner.PointToClient(screen));
    }
}
}
