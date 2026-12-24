using System;
using System.Drawing;
using System.Windows.Forms;

namespace QingJie {
// Use real menu items so keyboard navigation, focus and submenus behave like desktop menus.
internal sealed class Popup : ContextMenuStrip {
    static int D(float n){return (int)Math.Round(n*Art.Scale());}
    sealed class Entry : ToolStripMenuItem {
        internal Tool? Glyph;
        internal string Key;
    }
    sealed class PaintMenu : ToolStripProfessionalRenderer {
        internal PaintMenu(){RoundedEdges=false;}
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
                using(Pen p=new Pen(Art.Muted,Art.Scale()*1.2f)){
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
        Font=Art.Font(D(14));BackColor=Color.White;ForeColor=Art.Ink;Cursor=Cursors.Default;
        ShowImageMargin=false;ShowCheckMargin=false;Padding=new Padding(0,D(6),0,D(6));
        Renderer=new PaintMenu();DropShadowEnabled=true;MinimumSize=new Size(D(236),0);
    }
    public override Size GetPreferredSize(Size proposedSize){
        Size size=base.GetPreferredSize(proposedSize);
        size.Width=Math.Max(MinimumSize.Width,size.Width);return size;
    }
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Native.Round(Handle,true);}
    internal ToolStripMenuItem Command(string label,Action run,string key=null,bool enabled=true,Tool? glyph=null){
        ToolStripMenuItem item=new Entry{Text=label,AutoSize=false,Size=new Size(MinimumSize.Width,D(36)),Key=key,Glyph=glyph,
            Enabled=enabled,ShowShortcutKeys=false,Margin=Padding.Empty,Padding=Padding.Empty};
        if(run!=null)item.Click+=delegate{try{run();}catch(Exception ex){Images.Error(SourceControl,ex);}};
        Items.Add(item);
        if(!string.IsNullOrEmpty(key)){
            using(Font keyFont=Art.Font(D(12))){
                int width=D(glyph.HasValue?72:44)+TextRenderer.MeasureText(label,Font).Width+TextRenderer.MeasureText(key,keyFont).Width;
                if(width>MinimumSize.Width){
                    MinimumSize=new Size(width,0);
                    foreach(ToolStripItem child in Items)child.Width=width;
                }
            }
        }
        return item;
    }
    internal Popup Group(string title,Tool glyph){
        var child=new Popup();Command(title,null,glyph:glyph).DropDown=child;return child;
    }
    internal void Divide(){Items.Add(new ToolStripSeparator{AutoSize=false,Size=new Size(MinimumSize.Width,D(9)),Margin=Padding.Empty});}
    internal void OpenAt(Control owner,Rectangle anchor,bool rightAlign=true){
        Closed+=delegate{if(owner.IsHandleCreated&&!owner.IsDisposed)owner.BeginInvoke(new Action(Dispose));else Dispose();};
        Rectangle area=Screen.FromRectangle(owner.RectangleToScreen(anchor)).WorkingArea;
        Size size=GetPreferredSize(Size.Empty);
        int offset=D(5);
        Point screen=owner.PointToScreen(new Point(rightAlign?anchor.Right-size.Width:anchor.Left,anchor.Bottom+offset));
        if(screen.Y+size.Height>area.Bottom)screen.Y-=size.Height+anchor.Height+2*offset;
        screen.X=Art.Clamp(screen.X,area.Left,area.Right-size.Width);screen.Y=Art.Clamp(screen.Y,area.Top,area.Bottom-size.Height);
        Show(owner,owner.PointToClient(screen));
    }
}
}
