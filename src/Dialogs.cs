using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;

namespace QingJie {
internal sealed class Prefs : PanelForm {
    ComboBox combo=new ComboBox();CheckBox hide=new CheckBox();
    internal Prefs(Home app):base("截图设置",383,236) {
        StartPosition=FormStartPosition.CenterParent;
        combo.DropDownStyle=ComboBoxStyle.DropDownList;combo.Bounds=R(132,26,218,34);
        combo.Items.Add("关闭全局快捷键");
        Keys[] mods={Keys.Control|Keys.Alt,Keys.Control|Keys.Shift,Keys.Alt|Keys.Shift};
        foreach(Keys mod in mods)foreach(Keys code in new Keys[]{Keys.X,Keys.S,Keys.Z,Keys.Q,Keys.D,Keys.R,Keys.C,Keys.F1,Keys.F2,Keys.F3,Keys.F6,Keys.F8,Keys.F10})combo.Items.Add(Home.FormatKey(mod|code));
        combo.SelectedIndex=Math.Max(0,combo.Items.IndexOf(Home.FormatKey(app.Shortcut)));
        hide.Text="截图前隐藏轻截主窗口";hide.Checked=app.HideWindow;hide.Bounds=R(26,76,323,29);
        Controls.AddRange(new Control[]{combo,hide});
        Add(Tool.Cancel,"取消",R(155,170,91,40),Close);
        Add(Tool.Ok,"保存",R(255,170,100,40),delegate{
            Keys k=Keys.None;
            if(combo.SelectedIndex>0)foreach(string v in combo.Text.Split('+')){
                string key=v.Trim();k|=key=="Ctrl"?Keys.Control:key=="Alt"?Keys.Alt:key=="Shift"?Keys.Shift:(Keys)Enum.Parse(typeof(Keys),key);
            }
            if(!app.SetShortcut(k)){MessageBox.Show(this,"这组快捷键已被占用，请换一组。原设置已保留。","轻截");return;}
            app.HideWindow=hide.Checked;DialogResult=DialogResult.OK;Close();
        }).Primary=true;
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);Art.Quality(e.Graphics);Caption(e.Graphics,"全局快捷键",R(25,24,107,30),14,true);
        Caption(e.Graphics,"仅在轻截运行时生效，退出后释放快捷键。",R(25,110,342,30),13,false,Art.Muted);
    }
}
internal sealed class Readout : PanelForm {
    TextBox body=new TextBox();
    ActionButton convert;
    string before;
    internal Readout(string title,string text,bool help=false):base(title,516,430) {
        StartPosition=FormStartPosition.CenterScreen;
        body.Multiline=true;body.ReadOnly=help;body.BackColor=Art.Surface;body.ForeColor=Art.Ink;
        body.BorderStyle=BorderStyle.None;body.Bounds=R(24,24,468,322);body.MaxLength=0;
        body.ScrollBars=ScrollBars.Vertical;body.Text=text;body.Font=Art.Font(D(15));Controls.Add(body);
        body.Select(0,0);
        if(!help) {
            convert=Add(Tool.Translate,"离线翻译",R(15,368,95,42),ConvertText,"中英互译，可先选中文字");
            Add(Tool.Share,"网页翻译",R(114,368,93,42),delegate{Web("https://www.bing.com/translator","必应翻译");});
            Add(Tool.Save,"另存文本",R(211,368,91,42),delegate{
                using(SaveFileDialog d=new SaveFileDialog{Filter="文本|*.txt",FileName=Images.Stamp,DefaultExt="txt"})
                    if(d.ShowDialog(this)==DialogResult.OK)File.WriteAllText(d.FileName,body.Text,System.Text.Encoding.UTF8);
            });
            Add(Tool.Ok,"复制文字",R(399,368,101,42),delegate{Images.ClipText(Chosen());DialogResult=DialogResult.OK;Close();}).Primary=true;
        }
        ActionButton quit=Add(Tool.Close,"关闭",R(help?390:313,368,help?108:80,42),Close);
        CancelButton=quit;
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
        Images.ClipText(Chosen());Process.Start(new ProcessStartInfo(url){UseShellExecute=true});DialogResult=DialogResult.OK;Close();
    }
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);Art.Quality(e.Graphics);Art.Fill(e.Graphics,R(15,14,486,342),D(8),Art.Surface);}
}
internal sealed class Correction : PanelForm {
    readonly TextBox field=new TextBox();
    internal string Value{get{return field.Text.Trim();}}
    internal Correction(string text):base("校对这一行译文",458,162){
        field.Bounds=R(17,16,424,77);field.Multiline=true;field.ScrollBars=ScrollBars.Vertical;
        field.Text=text;field.Font=Art.Font(D(16));Controls.Add(field);
        StartPosition=FormStartPosition.CenterScreen;
        CancelButton=Add(Tool.Close,"取消",R(257,106,87,39),Close);
        ActionButton confirm=Add(Tool.Ok,"确定",R(351,106,90,39),delegate{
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
        ContextMenuStrip m=Images.Menu();
        Images.Add(m,"复制图片     Ctrl+C",delegate{Images.Clip(img);});
        Images.Add(m,"另存为       Ctrl+S",delegate{Images.Save(this,img);});
        Images.Add(m,"继续编辑",delegate{if(Edit!=null)Edit(Images.Copy(img));});
        Images.Add(m,"本地收藏",delegate{Images.Favorite(img);});
        m.Items.Add(new ToolStripSeparator());
        Images.Add(m,"原始大小     1",delegate{ResizeTo(1,Point.Empty);});
        Images.Add(m,"切换置顶",delegate{TopMost=!TopMost;});
        Images.Add(m,"透明度 100%",delegate{Opacity=1;});Images.Add(m,"透明度 70%",delegate{Opacity=.70;});Images.Add(m,"透明度 40%",delegate{Opacity=.40;});
        m.Items.Add(new ToolStripSeparator());
        Images.Add(m,"关闭贴图     Esc",Close);ContextMenuStrip=m;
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
    protected override void OnMouseUp(MouseEventArgs e){moving=false;Capture=false;}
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
