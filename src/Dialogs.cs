using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;

namespace QingJie {
internal sealed class Prefs : PanelForm {
    readonly ShortcutBox shortcut;
    readonly CheckBox hide=new CheckBox();
    internal Prefs(Home app):base("截图设置",383,236) {
        StartPosition=FormStartPosition.CenterParent;
        shortcut=new ShortcutBox(app.Shortcut,Rectangle.Empty,Tip);
        BindBounds(shortcut,new Rectangle(118,20,237,38));
        hide.Text="截图前隐藏轻截主窗口";hide.Checked=app.HideWindow;BindBounds(hide,new Rectangle(26,96,323,29));
        Controls.AddRange(new Control[]{shortcut,hide});
        Add(Tool.Back,"恢复默认",new Rectangle(14,170,82,40),delegate{
            shortcut.Choose(Hotkeys.Default);shortcut.Focus();
        },"恢复默认快捷键  "+Hotkeys.Format(Hotkeys.Default)).Bare=true;
        CancelButton=Add(Tool.Cancel,"取消",new Rectangle(155,170,91,40),Close);
        ActionButton save=Add(Tool.Ok,"保存",new Rectangle(255,170,100,40),delegate{
            if(shortcut.Error!=null){shortcut.Focus();return;}
            if(!app.SetShortcut(shortcut.Value,hide.Checked)){shortcut.Conflict();return;}
            DialogResult=DialogResult.OK;Close();
        });
        save.Primary=true;AcceptButton=save;ActiveControl=shortcut;
    }
    internal void RegisteredKey(Keys key) {
        if(shortcut.Focused)shortcut.Choose(key);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);Art.Quality(e.Graphics);Caption(e.Graphics,"全局快捷键",R(25,24,107,30),14,true);
        string hint=shortcut.Value==Keys.None?"按下新快捷键，或保存后仅用鼠标截图。":
            shortcut.Focused?"请按下组合键或单个功能键，按退格键清空。":"点击输入框，再按下组合键或单个功能键。";
        Caption(e.Graphics,shortcut.Error??hint,R(25,61,341,25),13,false,shortcut.Error==null?Art.Muted:Art.Red);
        Caption(e.Graphics,"快捷键仅在轻截运行时生效。",R(25,123,342,25),13,false,Art.Muted);
    }
}
internal sealed class Readout : PanelForm {
    const string RepositoryUrl="https://github.com/MinamiYamada-afk/QingJie";
    internal Action<ProcessStartInfo> OpenBrowser=info=>Process.Start(info);
    internal Action<string> CopyText=Images.ClipText;
    TextBox body=new TextBox();
    ActionButton convert;
    string before;
    internal Readout(string title,string text,bool help=false):base(title,516,430) {
        StartPosition=FormStartPosition.CenterScreen;
        body.Multiline=true;body.ReadOnly=help;body.BackColor=Art.Surface;body.ForeColor=Art.Ink;
        body.BorderStyle=BorderStyle.None;BindBounds(body,new Rectangle(24,24,468,322));body.MaxLength=0;
        body.ScrollBars=ScrollBars.Vertical;body.Text=text;BindFont(body,15);Controls.Add(body);
        body.Select(0,0);
        if(help) {
            AddRepositoryLink();
        }else{
            convert=Add(Tool.Translate,"离线翻译",new Rectangle(15,368,95,42),ConvertText,"中英互译，可先选中文字");
            Add(Tool.Translate,"网页翻译",new Rectangle(114,368,93,42),delegate{Web("https://www.bing.com/translator","必应翻译");});
            Add(Tool.Save,"另存文本",new Rectangle(211,368,91,42),delegate{
                using(SaveFileDialog d=new SaveFileDialog{Filter="文本|*.txt",FileName=Images.Stamp,DefaultExt="txt"})
                    if(d.ShowDialog(this)==DialogResult.OK)File.WriteAllText(d.FileName,body.Text,System.Text.Encoding.UTF8);
            });
            Add(Tool.Ok,"复制文字",new Rectangle(399,368,101,42),delegate{CopyText(Chosen());DialogResult=DialogResult.OK;Close();}).Primary=true;
        }
        ActionButton quit=Add(Tool.Close,"关闭",new Rectangle(help?430:313,368,help?71:80,42),Close);
        CancelButton=quit;
    }
    void AddRepositoryLink(){
        var label=new Label{Text="GitHub 仓库",ForeColor=Art.Muted};
        BindBounds(label,new Rectangle(16,365,318,20));BindFont(label,13);Controls.Add(label);
        LinkLabel link=new LinkLabel{
            Text=RepositoryUrl,
            LinkColor=Color.FromArgb(5,119,64),ActiveLinkColor=Art.Ink,TabStop=true,
            AccessibleName="在默认浏览器中打开轻截的 GitHub 仓库",AccessibleDescription=RepositoryUrl
        };
        BindBounds(link,new Rectangle(16,386,318,25));BindFont(link,13,true);
        Tip.SetToolTip(link,"在默认浏览器中打开 "+RepositoryUrl);
        link.LinkClicked+=delegate{
            try{OpenBrowser(new ProcessStartInfo(RepositoryUrl){UseShellExecute=true});}
            catch(Exception){MessageBox.Show(this,"无法打开默认浏览器。请点「复制链接」，将仓库地址粘贴到浏览器中。","轻截",MessageBoxButtons.OK,MessageBoxIcon.Information);}
        };
        Controls.Add(link);
        ActionButton copy=null;
        copy=Add(Tool.CopyText,"复制链接",new Rectangle(340,368,82,42),delegate{
            CopyText(RepositoryUrl);copy.Text="已复制";
        });
        copy.Leave+=delegate{copy.Text="复制链接";};
    }
    string Chosen(){return body.SelectionLength==0?body.Text:body.SelectedText;}
    async void ConvertText(){
        if(before!=null){body.Text=before;before=null;convert.Text="离线翻译";return;}
        string source=Chosen();
        if(string.IsNullOrWhiteSpace(source))return;
        convert.Text="翻译中…";convert.Enabled=false;body.ReadOnly=true;
        try{
            Translation t=await Offline.Run(this,source.Replace("\r\n","\n").Split('\n'));
            if(!IsDisposed&&Visible){before=body.Text;body.Text=t.Plain;}
        }catch(OperationCanceledException){}
        catch(Exception ex){if(!IsDisposed&&Visible)Images.Error(this,ex);}
        finally{
            if(!IsDisposed){convert.Text=before==null?"离线翻译":"查看原文";convert.Enabled=true;body.ReadOnly=false;}
        }
    }
    void Web(string url,string service){
        if(MessageBox.Show(this,"将复制文字并在浏览器中打开"+service+"。需要你自行粘贴文字，轻截不会自动提交。","轻截",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        CopyText(Chosen());OpenBrowser(new ProcessStartInfo(url){UseShellExecute=true});DialogResult=DialogResult.OK;Close();
    }
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);Art.Quality(e.Graphics);Art.Fill(e.Graphics,R(15,14,486,342),D(8),Art.Surface);}
}
internal sealed class Correction : PanelForm {
    readonly TextBox field=new TextBox();
    internal string Value{get{return field.Text.Trim();}}
    internal Correction(string text):base("校对这一行译文",458,162){
        field.Multiline=true;field.ScrollBars=ScrollBars.Vertical;BindBounds(field,new Rectangle(17,16,424,77));
        field.Text=text;BindFont(field,16);Controls.Add(field);
        StartPosition=FormStartPosition.CenterScreen;
        CancelButton=Add(Tool.Close,"取消",new Rectangle(257,106,87,39),Close);
        ActionButton confirm=Add(Tool.Ok,"确定",new Rectangle(351,106,90,39),delegate{
            if(Value.Length==0)return;
            DialogResult=DialogResult.OK;Close();
        });
        confirm.Primary=true;AcceptButton=confirm;
    }
}
internal sealed class Pinned : Form {
    readonly Bitmap img;
    float zoom=1;
    internal Action<Bitmap> Edit;
    Point anchor,initial;bool moving;
    internal Pinned(Bitmap bitmap,Point position) {
        img=bitmap;AutoScaleMode=AutoScaleMode.None;
        Text="轻截 · 贴图";Icon=Images.AppIcon;
        TopMost=true;ShowInTaskbar=false;DoubleBuffered=true;FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;BackColor=Art.Accent;
        Rectangle monitor=Screen.FromPoint(position).WorkingArea;
        zoom=Math.Min(1,Math.Min((monitor.Width-4f)/img.Width,(monitor.Height-4f)/img.Height));
        Location=position;ResizeTo(zoom,Point.Empty);
        Cursor=Cursors.SizeAll;
        Popup m=new Popup();
        m.Command("复制图片",delegate{Images.Clip(img);},"Ctrl+C",glyph:Tool.CopyText);
        m.Command("另存为",delegate{Images.Save(this,img);},"Ctrl+S",glyph:Tool.Save);
        m.Command("继续编辑",delegate{if(Edit!=null)Edit(Images.Copy(img));},glyph:Tool.Edit);
        m.Divide();
        m.Command("原始大小",delegate{ResizeTo(1,Point.Empty);},"1",glyph:Tool.ActualSize);
        m.Command("切换置顶",delegate{TopMost=!TopMost;},glyph:Tool.Pin);
        Popup opacity=m.Group("透明度",Tool.Oval);
        foreach(int value in new[]{100,70,40})opacity.Command(value+"%",delegate{Opacity=value/100.0;});
        m.Divide();m.Command("关闭贴图",Close,"Esc",glyph:Tool.Close);ContextMenuStrip=m;
    }
    void ResizeTo(float newZoom,Point at){
        Rectangle m=Screen.FromPoint(Location).WorkingArea;
        newZoom=Math.Max(0.002f,Math.Min(Math.Min(8,30000f/Math.Max(img.Width,img.Height)),newZoom));
        int w=Math.Max(6,(int)(img.Width*newZoom))+2,h=Math.Max(6,(int)(img.Height*newZoom))+2;
        int x=Left+(int)(at.X*(1-newZoom/zoom)),y=Top+(int)(at.Y*(1-newZoom/zoom));
        zoom=newZoom;
        Bounds=new Rectangle(Art.Clamp(x,m.Left-Math.Max(0,w-m.Width),m.Right-Math.Min(m.Width,w)),
            Art.Clamp(y,m.Top-Math.Max(0,h-m.Height),m.Bottom-Math.Min(m.Height,h)),w,h);
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.InterpolationMode=zoom>=1?System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor:System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        e.Graphics.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
        e.Graphics.DrawImage(img,new Rectangle(1,1,Width-2,Height-2),new Rectangle(Point.Empty,img.Size),GraphicsUnit.Pixel);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Left){if(e.Clicks==2){Close();return;}moving=true;Capture=true;anchor=Cursor.Position;initial=Location;}
    }
    protected override void OnMouseMove(MouseEventArgs e){if(moving)Location=new Point(initial.X+Cursor.Position.X-anchor.X,initial.Y+Cursor.Position.Y-anchor.Y);}
    protected override void WndProc(ref Message m){
        if(moving&&Native.OtherButtonUp(m.Msg,MouseButtons.Left))return;
        base.WndProc(ref m);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)moving=false;base.OnMouseCaptureChanged(e);}
    protected override void OnMouseUp(MouseEventArgs e){if(e.Button==MouseButtons.Left){moving=false;Capture=false;}}
    protected override void OnMouseWheel(MouseEventArgs e) {
        if(ModifierKeys==Keys.Control)Opacity=Math.Max(.15,Math.Min(1,Opacity+Math.Sign(e.Delta)*.1));
        else ResizeTo(zoom*(e.Delta>0?1.15f:1/1.15f),e.Location);
    }
    protected override bool ProcessCmdKey(ref Message m,Keys key){
        try{
            if(key==Keys.Escape){Close();return true;}
            if(key==(Keys.Control|Keys.C)){Images.Clip(img);return true;}
            if(key==(Keys.Control|Keys.S)){Images.Save(this,img);return true;}
            if(key==Keys.D1){ResizeTo(1,Point.Empty);return true;}
        }catch(Exception ex){Images.Error(this,ex);}
        return base.ProcessCmdKey(ref m,key);
    }
    protected override void Dispose(bool disposing){if(disposing){img.Dispose();if(ContextMenuStrip!=null)ContextMenuStrip.Dispose();}base.Dispose(disposing);}
}
}
