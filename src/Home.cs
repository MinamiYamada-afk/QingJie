using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Collections.Generic;
using System.Diagnostics;

namespace QingJie {
internal sealed class ActionButton : Button {
    internal Tool Glyph;internal string Detail="";internal bool Primary, Bare, Danger;
    bool hover,pressed;
    internal ActionButton(Tool t,string label,Rectangle bounds,Action action) {
        Text=label;Glyph=t;Bounds=bounds;Cursor=Cursors.Hand;
        AccessibleName=label.Length>0?label:t.ToString();
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        Click+=delegate {try {action();}catch(Exception e){Images.Error(FindForm(),e);}};
    }
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=false;pressed=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnPaint(PaintEventArgs e){
        Graphics g=e.Graphics;Art.Quality(g);
        float u=Art.Scale(),w=Width,h=Height;
        Color bg=Primary?(pressed?Color.FromArgb(5,155,77):hover?Color.FromArgb(18,181,95):Art.Bright):
            pressed?Art.Border:hover?(Danger?Art.Red:Color.FromArgb(244,244,244)):Bare?Parent.BackColor:Color.White;
        Color c=Enabled?(Primary||Danger&&hover?Color.White:Art.Ink):Color.Silver;
        g.Clear(Parent.BackColor);
        RectangleF r=new RectangleF(1,1,w-2,h-2);
        Art.Fill(g,r,5*u,bg);
        if(!Primary&&!Bare) Art.Stroke(g,r,5*u,Art.Border,u);
        if(Focused&&ShowFocusCues)Art.Stroke(g,new RectangleF(3,3,w-6,h-6),6*u,Primary?Color.White:Art.Accent,u);
        if(Detail.Length>0) {
            Art.Icon(g,Glyph,new RectangleF(17*u,h/2-10*u,20*u,20*u),c);
            Art.Label(g,Text,new RectangleF(46*u,0,w-46*u,h),15*u,c,true,StringAlignment.Near);
            float room=w-(Text.Length>2?127:98)*u, size=12*u;
            string label=Detail;
            using(Font f=Art.Font(size)){
                if(g.MeasureString(label,f).Width>room)label=label.Replace(" + ","+");
                size*=Math.Min(1,room/g.MeasureString(label,f).Width);
            }
            Art.Label(g,label,new RectangleF(w-14*u-room,0,room,h),size,c,false,StringAlignment.Far);
        } else if(Text.Length==0) {
            float n=(Bare?17:20)*u;
            Art.Icon(g,Glyph,new RectangleF((w-n)/2,(h-n)/2,n,n),Danger&&!hover?Art.Muted:c,1.8f);
        } else {
            Art.Label(g,Text,new RectangleF(0,0,w,h),13*u,c,Primary);
        }
    }
}
internal class PanelForm : Form {
    internal readonly float U=Art.Scale();
    internal readonly ToolTip Tip=new ToolTip{InitialDelay=350,ReshowDelay=100,ShowAlways=true};
    internal int D(float x){return (int)Math.Round(x*U);}
    internal Rectangle R(float x,float y,float w,float h){return new Rectangle(D(x),D(y),D(w),D(h));}
    internal PanelForm(string title,int w,int h,bool frameless=false) {
        Text=title;Icon=Images.AppIcon;AutoScaleMode=AutoScaleMode.None;
        Font=Art.Font(D(14));ForeColor=Art.Ink;
        BackColor=Color.White;DoubleBuffered=true;KeyPreview=true;
        FormBorderStyle=frameless?FormBorderStyle.None:FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(D(w),D(h));
        ShowInTaskbar=frameless;
    }
    internal ActionButton Add(Tool t,string label,Rectangle r,Action a,string tip=""){
        ActionButton b=new ActionButton(t,label,r,a);Controls.Add(b);
        if(tip.Length!=0){Tip.SetToolTip(b,tip);b.AccessibleName=tip;}
        return b;
    }
    internal void Caption(Graphics g,string s,Rectangle r,float n,bool bold=false,Color? color=null) {
        Art.Label(g,s,r,D(n),color??Art.Ink,bold,StringAlignment.Near);
    }
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e); Native.Round(Handle,true);}
    protected override void OnMouseDown(MouseEventArgs e) {
        if(e.Button==MouseButtons.Left && FormBorderStyle==FormBorderStyle.None)Native.Drag(this);
        base.OnMouseDown(e);
    }
    protected override void Dispose(bool disposing){if(disposing)Tip.Dispose();base.Dispose(disposing);}
}
internal sealed class Home : PanelForm {
    internal const int HotID=0x712;
    internal Keys Shortcut=Hotkeys.Default;
    internal bool HideWindow=true;
    internal int Delay;
    bool active,exiting,busy,restoreOnCancel,quickTranslate;
    NotifyIcon tray;
    readonly string cfg;
    Prefs preferences;
    ActionButton capture,delay;
    readonly Timer wait=new Timer();
    internal Home(string settingsFile=null):base("轻截",334,166,true) {
        BackColor=Color.White;AllowDrop=true;
        cfg=settingsFile??Path.Combine(Images.DataDir,"settings.ini");
        ReadPrefs();
        capture=Add(Tool.Capture,"截图",R(17,52,218,48),delegate{Snap(Delay);});
        capture.Primary=true;
        Add(Tool.Translate,"翻译",R(241,52,76,48),delegate{Snap(Delay,true);},"框选后直接离线翻译");
        Add(Tool.Min,"",R(259,6,32,30),Hide,"最小化到托盘").Bare=true;
        ActionButton close=Add(Tool.Close,"",R(294,6,32,30),ExitApp,"退出轻截");
        close.Bare=close.Danger=true;
        delay=Add(Tool.Clock,"",R(10,113,91,34),DelayMenu,"设置截图延时");delay.Bare=true;
        Add(Tool.Folder,"",R(117,113,36,34),OpenImage,"打开图片  Ctrl + O").Bare=true;
        Add(Tool.Paste,"",R(158,113,36,34),Paste,"从剪贴板粘贴图片  Ctrl + V").Bare=true;
        Add(Tool.Star,"",R(199,113,36,34),Images.OpenFavorites,"本地收藏").Bare=true;
        Add(Tool.Info,"",R(240,113,36,34),Help,"使用帮助").Bare=true;
        Add(Tool.Settings,"",R(281,113,36,34),Settings,"快捷键与设置").Bare=true;
        RefreshControls();
        wait.Tick+=delegate {wait.Stop();Take();};
        DragEnter+=delegate(object s,DragEventArgs e){if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
        DragDrop+=delegate(object s,DragEventArgs e){string[] f=(string[])e.Data.GetData(DataFormats.FileDrop);if(f!=null&&f.Length>0)OpenFile(f[0]);};
    }
    void ReadPrefs(){
        try{
            if(!File.Exists(cfg))return;
            string[] lines=File.ReadAllLines(cfg);int v;
            if(lines.Length>=3){
                if(int.TryParse(lines[0],out v)&&Hotkeys.Problem((Keys)v)==null)Shortcut=(Keys)v;
                HideWindow=lines[1]!="0";
                if(int.TryParse(lines[2],out v)&&(v==0||v==2||v==5||v==10))Delay=v;
            }
        }catch{}
    }
    void SavePrefs(Keys key,bool hide){
        Directory.CreateDirectory(Path.GetDirectoryName(cfg));
        File.WriteAllLines(cfg,new string[]{((int)key).ToString(),hide?"1":"0",Delay.ToString()});
    }
    internal bool SetShortcut(Keys k,bool? saveHideWindow=null){
        if(Hotkeys.Problem(k)!=null)return false;
        bool change=!active||Shortcut!=k;
        int nextID=active&&currentID==HotID?HotID+1:HotID;
        if(change&&k!=Keys.None) {
            uint mod=0x4000u|((k&Keys.Control)!=0?2u:0)|((k&Keys.Alt)!=0?1u:0)|((k&Keys.Shift)!=0?4u:0);
            if(!Native.RegisterHotKey(Handle,nextID,mod,(uint)(k&Keys.KeyCode)))return false;
        }
        // Keep the old registration until both registration and persistence succeed.
        if(saveHideWindow.HasValue) {
            try{SavePrefs(k,saveHideWindow.Value);}
            catch{
                if(change&&k!=Keys.None)Native.UnregisterHotKey(Handle,nextID);
                throw;
            }
            HideWindow=saveHideWindow.Value;
        }
        if(!change)return true;
        if(active)Native.UnregisterHotKey(Handle,currentID);
        currentID=nextID;active=k!=Keys.None;Shortcut=k;return true;
    }
    int currentID=HotID;
    protected override void OnShown(EventArgs e) {
        base.OnShown(e);SetShortcut(Shortcut);
        tray=new NotifyIcon{Icon=Images.AppIcon,Visible=true};
        tray.MouseClick+=delegate(object sender,MouseEventArgs arg){if(arg.Button==MouseButtons.Left)Snap(Delay);};
        RefreshControls();
    }
    void RefreshControls(){
        capture.Detail=active?Hotkeys.Format(Shortcut):Shortcut==Keys.None?"仅用鼠标":"快捷键被占用";
        capture.Text=Delay>0?"延时截图":"截图";capture.Invalidate();
        delay.Text=Delay==0?"无延时  ▾":Delay+" 秒后  ▾";
        if(tray!=null){
            tray.Text="轻截  ·  "+(active?Hotkeys.Format(Shortcut):"点击截图");
            ContextMenuStrip m=Images.Menu();
            Images.Add(m,"开始截图    "+(active?Hotkeys.Format(Shortcut):""),delegate{Snap(Delay);});
            Images.Add(m,"截图翻译",delegate{Snap(Delay,true);});
            Images.Add(m,"延时 3 秒截图",delegate{Snap(3);});
            Images.Add(m,"打开轻截",ShowHome);
            Images.Add(m,"本地收藏",Images.OpenFavorites);
            Images.Add(m,"设置",delegate{ShowHome();Settings();});
            m.Items.Add(new ToolStripSeparator());Images.Add(m,"退出轻截",ExitApp);
            if(tray.ContextMenuStrip!=null)tray.ContextMenuStrip.Dispose();tray.ContextMenuStrip=m;
        }
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);Graphics g=e.Graphics;Art.Quality(g);
        Art.Stroke(g,new Rectangle(0,0,Width-1,Height-1),D(8),Art.Border);
        Art.Logo(g,R(18,13,20,20));
        Caption(g,"轻截",R(46,9,68,27),14,true);
        using(Pen p=new Pen(Art.Border))g.DrawLine(p,D(104),D(122),D(104),D(138));
        bool conflict=Shortcut!=Keys.None&&!active&&tray!=null;
        if(conflict)Caption(g,"请在设置中换快捷键",R(101,9,151,27),12,false,Art.Red);
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x312&&active&&m.WParam.ToInt32()==currentID){
            if(preferences!=null)preferences.RegisteredKey(Shortcut);
            else Snap(Delay);
            return;
        }
        base.WndProc(ref m);
    }
    void DelayMenu(){
        ContextMenuStrip m=Images.Menu();
        foreach(int sec in new int[]{0,2,5,10}){
            int val=sec;Images.Add(m,(Delay==sec?"✓  ":"    ")+(sec==0?"无延时":sec+" 秒后截图"),delegate{
                Delay=val;
                try{SavePrefs(Shortcut,HideWindow);}catch(Exception ex){Images.Error(this,ex);}
                RefreshControls();
            });
        }
        m.Closed+=delegate{BeginInvoke(new Action(m.Dispose));};
        m.Show(delay,new Point(0,delay.Height));
    }
    internal void ShowHome(){
        if(busy||exiting)return;
        if(!Visible)Show();WindowState=FormWindowState.Normal;Activate();Native.SetForegroundWindow(Handle);
    }
    void ExitApp(){exiting=true;Close();}
    void Settings(){
        if(busy||preferences!=null)return;
        using(Prefs dialog=new Prefs(this)){
            preferences=dialog;
            try{if(dialog.ShowDialog(this)==DialogResult.OK)RefreshControls();}
            finally{preferences=null;}
        }
    }
    void Help(){
        string text="轻截    1.0    ·    Windows 独立版\r\n\r\n拖动框选，或单击选中窗口。Ctrl + A 选中当前屏幕。框选前按 Ctrl + C 复制颜色值。\r\n\r\n拖动手柄裁剪，方向键微调。按住 Shift 画正方形、正圆或直线。用选择工具拖动标注，双击文字可修改，Delete 删除选中标注。\r\n\r\nCtrl + Z 撤销，Ctrl + Y 重做。Ctrl + S 另存，Ctrl + T 置顶，双击或回车复制，右键退一步，Esc 取消。\r\n\r\n长截图时框住滚动内容，在原页面慢慢向下或向上滚动。避开固定栏、视频与悬浮按钮。完成后可继续裁剪和标注。\r\n\r\n所有识别都在本机完成。一键打码根据画面估计头像、昵称和敏感号码，请检查结果，必要时用实色遮挡补全。\r\n\r\n二维码识别使用 ZXing.Net 0.16.11，Michael Jahn 与 ZXing 作者，Apache 2.0。\r\n\r\n";
        text=text.Replace("1.0    ·","1.2    ·").Replace("拖动框选，","在「设置」点快捷键框，直接按下组合键或 F8 等功能键。按退格键可清空，点「保存」生效。\r\n\r\n点击主窗口的「翻译」直接框选中英文，或在截图后点击文字工具右侧的「文/A」。空格可在译文和原文间切换。Ctrl + Shift + C 复制译文。\r\n\r\n点「…」可选移动、序号、荧光笔、一键打码和二维码。按 V 返回选择工具。\r\n\r\n拖动框选，");
        foreach(string file in new[]{"Notices.txt","Apache.txt","MPL-2.0.txt","WebView2-LICENSE.txt","WebView2-NOTICE.txt"})
            using(StreamReader reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(file)))text+="\r\n\r\n"+reader.ReadToEnd().Replace("\r\n","\n").Replace("\n","\r\n");
        using(Readout form=new Readout("使用帮助",text,true))form.ShowDialog(this);
    }
    void Snap(int seconds,bool translate=false){
        if(busy||exiting||!Enabled||preferences!=null)return;
        restoreOnCancel=Visible;quickTranslate=translate;
        busy=true;if(HideWindow)Hide();
        wait.Interval=seconds==0?175:seconds*1000;wait.Start();
    }
    void Take(){
        try{
            Rectangle desk=SystemInformation.VirtualScreen;
            List<Rectangle> windows=Native.Windows(desk);
            Bitmap frame=Native.Grab(desk);
            Hide();OpenEditor(frame,desk,windows);
        }catch(Exception e){busy=false;ShowHome();Images.Error(this,e);}
    }
    void OpenImage(){
        using(OpenFileDialog f=new OpenFileDialog()) {
            f.Filter="图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|所有文件|*.*";f.RestoreDirectory=true;
            if(f.ShowDialog(this)==DialogResult.OK)OpenFile(f.FileName);
        }
    }
    void OpenFile(string path){
        if(busy)return;
        try{using(Image img=Image.FromFile(path))EditImage(Images.Copy(img));}catch(Exception ex){Images.Error(this,ex);}
    }
    void Paste(){
        if(busy)return;
        using(Image img=Clipboard.GetImage()){
            if(img==null){MessageBox.Show(this,"剪贴板里没有图片。","轻截");return;}EditImage(Images.Copy(img));
        }
    }
    internal void EditImage(Bitmap b) {
        restoreOnCancel=true;busy=true;Hide();OpenEditor(b,Screen.FromPoint(Cursor.Position).Bounds,null);
    }
    void OpenEditor(Bitmap frame,Rectangle desk,List<Rectangle> windows){
        try{
            Editor ed=new Editor(frame,desk,windows){TranslateOnSelect=quickTranslate&&windows!=null};
            quickTranslate=false;
            ed.FormClosed+=delegate{
                busy=false;
                if(exiting)return;
                Rectangle? scroll=ed.ScrollArea;
                if(scroll.HasValue)StartScroll(scroll.Value);
                else if(ed.Pinned!=null)ShowPin(ed.Pinned,ed.PinLocation);
                else if(restoreOnCancel&&!ed.Finished)BeginInvoke(new Action(ShowHome));
            };
            ed.Show();ed.Activate();Native.SetForegroundWindow(ed.Handle);
        }catch{busy=false;frame.Dispose();throw;}
    }
    void StartScroll(Rectangle area){
        busy=true;
        BeginInvoke(new Action(delegate{
            try{
                ScrollPanel s=new ScrollPanel(area);
                s.FormClosed+=delegate{
                    busy=false;if(exiting)return;
                    if(s.Result!=null)EditImage(s.Result);
                    else if(restoreOnCancel)BeginInvoke(new Action(ShowHome));
                };
                s.Show();
            }catch(Exception ex){busy=false;ShowHome();Images.Error(this,ex);}
        }));
    }
    void ShowPin(Bitmap bmp,Point location) {
        Pinned p=new Pinned(bmp,location);
        p.Edit=delegate(Bitmap img){if(!busy)EditImage(img);else img.Dispose();};
        p.Show();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys k) {
        if(k==(Keys.Control|Keys.O)){OpenImage();return true;}
        if(k==(Keys.Control|Keys.V)){Paste();return true;}
        if(k==Keys.Escape){Hide();return true;}
        if(k==Keys.F1){Help();return true;}
        return base.ProcessCmdKey(ref msg,k);
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        exiting=true;wait.Stop();
        if(active)Native.UnregisterHotKey(Handle,currentID);
        if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();}
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing){if(disposing)wait.Dispose();base.Dispose(disposing);}
}
}
