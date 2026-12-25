using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Collections.Generic;
using System.Diagnostics;

namespace QingJie {
internal sealed class ActionButton : Button {
    internal Tool Glyph;internal string Detail="";internal bool Primary, Bare, Danger, Active, Viewer;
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
        float u=Art.Scale(this),w=Width,h=Height;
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
            float n=Viewer?Math.Min(w*.67f,(Glyph==Tool.Close||Glyph==Tool.Min||Glyph==Tool.Maximize||Glyph==Tool.Restore?15:19)*u):(Bare?17:20)*u;
            if(Viewer&&Enabled&&!(Danger&&hover))c=Active?Art.Bright:Color.FromArgb(75,75,75);
            Art.Icon(g,Glyph,new RectangleF((w-n)/2,(h-n)/2,n,n),Danger&&!hover&&!Viewer?Art.Muted:c,Viewer?1.38f:1.8f);
        } else {
            Art.Label(g,Text,new RectangleF(0,0,w,h),13*u,c,Primary);
        }
    }
}
internal class PanelForm : Form {
    internal float U {get;private set;}
    readonly Size logicalSize;
    readonly List<Action> dpiUpdates=new List<Action>();
    internal readonly ToolTip Tip=new ToolTip{InitialDelay=350,ReshowDelay=100,ShowAlways=true};
    internal int D(float x){return (int)Math.Round(x*U);}
    internal Rectangle R(float x,float y,float w,float h){return new Rectangle(D(x),D(y),D(w),D(h));}
    internal PanelForm(string title,int w,int h,bool frameless=false) {
        U=Art.Scale(Cursor.Position);logicalSize=new Size(w,h);
        Text=title;Icon=Images.AppIcon;AutoScaleMode=AutoScaleMode.None;
        BindFont(this,14);ForeColor=Art.Ink;
        BackColor=Color.White;DoubleBuffered=true;KeyPreview=true;
        FormBorderStyle=frameless?FormBorderStyle.None:FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(D(w),D(h));
        ShowInTaskbar=frameless;
    }
    // Always start from logical pixels so repeated monitor changes do not accumulate rounding errors.
    protected void BindBounds(Control control,Rectangle logical){
        Action update=delegate{control.Bounds=R(logical.X,logical.Y,logical.Width,logical.Height);};
        update();dpiUpdates.Add(update);
    }
    protected void BindFont(Control control,int pixels,bool fit=false){
        var font=new ControlFont(control);
        Action update=delegate{
            font.Set(D(pixels));
            if(!fit)return;
            int width=control.GetPreferredSize(Size.Empty).Width;
            if(width>control.Width)font.Set(Math.Max(1,(float)Math.Floor(control.Font.Size*control.Width/width)));
        };
        update();dpiUpdates.Add(update);
    }
    internal ActionButton Add(Tool t,string label,Rectangle logical,Action a,string tip=""){
        ActionButton b=new ActionButton(t,label,Rectangle.Empty,a);
        if(!logical.IsEmpty)BindBounds(b,logical);
        Controls.Add(b);
        if(tip.Length!=0){Tip.SetToolTip(b,tip);b.AccessibleName=tip;}
        return b;
    }
    internal void Caption(Graphics g,string s,Rectangle r,float n,bool bold=false,Color? color=null) {
        Art.Label(g,s,r,D(n),color??Art.Ink,bold,StringAlignment.Near);
    }
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);Native.Round(Handle,true);
        ApplyWindowScale(Art.WindowScale(this),Rectangle.Empty);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==Native.DpiChanged){
            ApplyWindowScale((m.WParam.ToInt64()&0xffff)/96f,Native.SuggestedBounds(m.LParam));
            m.Result=IntPtr.Zero;return;
        }
        base.WndProc(ref m);
    }
    internal void ApplyWindowScale(float scale,Rectangle suggested){
        if(scale<=0||scale==U||Disposing||IsDisposed)return;
        float previous=U;
        SuspendLayout();
        try{
            U=scale;
            foreach(Action update in dpiUpdates)update();
            ResizeForDpi(previous,suggested);
        }finally{ResumeLayout(true);}
        Invalidate(true);
    }
    protected virtual void ResizeForDpi(float previous,Rectangle suggested){
        if(!suggested.IsEmpty)Location=suggested.Location;
        ClientSize=new Size(D(logicalSize.Width),D(logicalSize.Height));
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if(e.Button==MouseButtons.Left && FormBorderStyle==FormBorderStyle.None)Native.Drag(this);
        base.OnMouseDown(e);
    }
    protected override void Dispose(bool disposing){if(disposing)Tip.Dispose();base.Dispose(disposing);}
}
internal sealed partial class Home : PanelForm {
    internal const int HotID=0x712;
    internal Keys Shortcut=Hotkeys.Default;
    internal bool HideWindow=true;
    internal int Delay;
    bool active,exiting,busy,restoreOnCancel,quickTranslate;
    // Native file dialogs can disable their owner without changing Control.Enabled.
    bool Available {get{return !exiting&&preferences==null&&Enabled&&(!IsHandleCreated||Native.IsWindowEnabled(Handle));}}
    bool CanEdit {get{return !busy&&Available;}}
    NotifyIcon tray;
    readonly string cfg;
    Prefs preferences;
    ActionButton capture,delay;
    readonly Timer wait=new Timer();
    internal Home(string settingsFile=null):base("轻截",334,166,true) {
        BackColor=Color.White;AllowDrop=true;
        cfg=settingsFile??Path.Combine(Images.DataDir,"settings.ini");
        ReadPrefs();
        capture=Add(Tool.Capture,"截图",new Rectangle(17,52,218,48),delegate{Snap(Delay);});
        capture.Primary=true;
        Add(Tool.Translate,"翻译",new Rectangle(241,52,76,48),delegate{Snap(Delay,true);},"框选后直接离线翻译");
        Add(Tool.Min,"",new Rectangle(259,6,32,30),Hide,"最小化到托盘").Bare=true;
        ActionButton close=Add(Tool.Close,"",new Rectangle(294,6,32,30),ExitApp,"退出轻截");
        close.Bare=close.Danger=true;
        delay=Add(Tool.Clock,"",new Rectangle(10,113,91,34),DelayMenu,"设置截图延时");delay.Bare=true;
        Add(Tool.Folder,"",new Rectangle(119,113,40,34),OpenImage,"打开图片  Ctrl + O").Bare=true;
        Add(Tool.Paste,"",new Rectangle(172,113,40,34),Paste,"从剪贴板粘贴图片  Ctrl + V").Bare=true;
        Add(Tool.Info,"",new Rectangle(225,113,40,34),Help,"关于轻截与使用帮助  F1").Bare=true;
        Add(Tool.Settings,"",new Rectangle(278,113,40,34),Settings,"快捷键与设置").Bare=true;
        RefreshControls();
        wait.Tick+=delegate{FinishCountdown(Take);};
        DragEnter+=delegate(object s,DragEventArgs e){
            e.Effect=DragDropEffects.None;
            try{
                if(CanEdit&&e.Data!=null&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=e.AllowedEffect&DragDropEffects.Copy;
            }catch(System.Runtime.InteropServices.ExternalException){}
        };
        DragDrop+=delegate(object s,DragEventArgs e){
            try{
                string file=DroppedFile(e.Data);
                if(file!=null)OpenFile(file);
            }catch(Exception ex){Images.Error(this,ex);}
        };
    }
    internal static string DroppedFile(IDataObject data){
        string[] files=data==null?null:data.GetData(DataFormats.FileDrop) as string[];
        return files!=null&&files.Length>0&&!string.IsNullOrWhiteSpace(files[0])?files[0]:null;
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
    void SavePrefs(Keys key,bool hide,int seconds){
        string path=Path.GetFullPath(cfg);
        string folder=Path.GetDirectoryName(path);
        Directory.CreateDirectory(folder);
        // Keep the last good file if writing or replacing the new settings fails.
        string temp=Path.Combine(folder,Path.GetRandomFileName());
        try{
            File.WriteAllLines(temp,new[]{((int)key).ToString(),hide?"1":"0",seconds.ToString()});
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }finally{
            if(File.Exists(temp))File.Delete(temp);
        }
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
            try{SavePrefs(k,saveHideWindow.Value,Delay);}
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
        tray=new NotifyIcon{Icon=Art.BrandIcon(SystemInformation.SmallIconSize.Width),Visible=true};
        tray.MouseClick+=delegate(object sender,MouseEventArgs arg){if(arg.Button==MouseButtons.Left)Snap(Delay);};
        RefreshControls();
    }
    internal Popup TrayMenu(){
        Popup m=new Popup();
        m.Command("开始截图",delegate{Snap(Delay);},Shortcut==Keys.None?null:Hotkeys.Format(Shortcut).Replace(" + ","+"),glyph:Tool.Capture);
        m.Command("截图翻译",delegate{Snap(Delay,true);},glyph:Tool.Translate);
        m.Command("延时截图",delegate{Snap(3);},"3 秒",glyph:Tool.Clock);
        m.Divide();
        m.Command("打开轻截",ShowHome,glyph:Tool.Full);
        m.Command("设置",delegate{ShowHome();Settings();},glyph:Tool.Settings);
        m.Divide();m.Command("退出轻截",ExitApp,glyph:Tool.Close);
        return m;
    }
    void RefreshControls(){
        capture.Detail=Shortcut==Keys.None?"仅用鼠标":Hotkeys.Format(Shortcut);
        capture.Text=Delay>0?"延时截图":"截图";capture.Invalidate();
        delay.Text=Delay==0?"无延时  ▾":Delay+" 秒后  ▾";
        if(tray!=null){
            tray.Text="轻截  ·  "+(active?Hotkeys.Format(Shortcut):"点击截图");
            Popup m=TrayMenu();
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
    void ChangeDelay(int seconds){
        if(!CanEdit)return;
        SavePrefs(Shortcut,HideWindow,seconds);
        Delay=seconds;
        RefreshControls();
    }
    void DelayMenu(){
        if(!CanEdit)return;
        Popup m=new Popup();
        foreach(int sec in new int[]{0,2,5,10}){
            int val=sec;
            m.Command(sec==0?"无延时":sec+" 秒后截图",delegate{ChangeDelay(val);},glyph:Delay==sec?Tool.Tick:Tool.Clock);
        }
        m.OpenAt(this,delay.Bounds,false);
    }
    internal void ShowHome(){
        if(busy||exiting)return;
        if(!Visible)Show();WindowState=FormWindowState.Normal;Activate();Native.SetForegroundWindow(Handle);
    }
    void ExitApp(){exiting=true;Close();}
    void Settings(){
        if(!CanEdit)return;
        using(Prefs dialog=new Prefs(this)){
            preferences=dialog;
            try{if(dialog.ShowDialog(this)==DialogResult.OK)RefreshControls();}
            finally{preferences=null;}
        }
    }
    void Help(){
        if(!CanEdit)return;
        using(Readout form=CreateHelp())form.ShowDialog(this);
    }
    internal static Readout CreateHelp(){
        string version=typeof(Home).Assembly.GetName().Version.ToString(3);
        string text="轻截    "+version+"    ·    Windows 独立版\r\n\r\n"+
            "在「设置」点快捷键框，直接按下组合键或 F8 等功能键。按退格键可清空，点「保存」生效。\r\n\r\n"+
            "拖动框选，或单击选中窗口。Ctrl + A 选中当前屏幕。框选前按 Ctrl + C 复制颜色值。\r\n\r\n"+
            "长截图  框选滚动内容，按 L 或点上下箭头。在选区内滚动，侧边预览会跟随拼接。按 E 继续编辑，Ctrl + S 保存，回车复制，Esc 取消。画面未对齐时往回滚动一点。\r\n\r\n"+
            "点主窗口的「翻译」框选中英文，或在截图后点文字工具右侧的「文/A」。空格切换译文和原文，Ctrl + Shift + C 复制译文。\r\n\r\n"+
            "Ctrl + R 提取文字，在右栏校对后再点翻译。中英文按行判断方向。增删整行后，请在文字栏右键翻译。金额、编号和重要信息请对照原图核实。\r\n\r\n"+
            "按 E 选表情。「…」包含一键打码、识别二维码、标注和选区工具。按 V 返回选择工具。\r\n\r\n"+
            "拖动手柄裁剪，方向键微调。按住 Shift 画正方形、正圆或直线。用选择工具拖动标注，双击文字可修改，Delete 删除选中标注。\r\n\r\n"+
            "Ctrl + Z 撤销，Ctrl + Y 重做。Ctrl + S 另存，Ctrl + T 置顶，双击或回车复制，右键退一步，Esc 取消。\r\n\r\n"+
            "所有识别都在本机完成。一键打码根据画面估计头像、昵称和敏感号码，请检查结果，必要时用实色遮挡补全。\r\n\r\n"+
            "二维码识别使用 ZXing.Net 0.16.11，Michael Jahn 与 ZXing 作者，Apache 2.0。\r\n\r\n";
        foreach(string file in new[]{"Notices.txt","Apache.txt","MPL-2.0.txt","WebView2-LICENSE.txt","WebView2-NOTICE.txt"})
            using(StreamReader reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(file)))text+="\r\n\r\n"+reader.ReadToEnd().Replace("\r\n","\n").Replace("\n","\r\n");
        return new Readout("关于轻截与使用帮助",text,true);
    }
    void Snap(int seconds,bool translate=false){
        if(!CanEdit)return;
        restoreOnCancel=Visible;quickTranslate=translate;
        busy=true;if(HideWindow)Hide();
        wait.Interval=seconds==0?175:seconds*1000;wait.Start();
    }
    void FinishCountdown(Action take){
        if(!wait.Enabled)return;
        wait.Stop();
        if(!Available){
            busy=quickTranslate=false;
            if(!exiting&&restoreOnCancel&&!Visible)Show();
            return;
        }
        take();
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
        if(!CanEdit)return;
        using(OpenFileDialog f=new OpenFileDialog()) {
            f.Filter="图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|所有文件|*.*";f.RestoreDirectory=true;
            if(f.ShowDialog(this)==DialogResult.OK)OpenFile(f.FileName);
        }
    }
    void OpenFile(string path){ImportImage(()=>Image.FromFile(path),ImportError);}
    void Paste(){ImportImage(Clipboard.GetImage,ImportError);}
    void ImportError(Exception ex){Images.Error(this,ex);}
    internal void ImportImage(Func<Image> read,Action<Exception> report){
        if(!CanEdit)return;
        try{
            using(Image img=read()){
                if(img==null)throw new InvalidOperationException("剪贴板里没有图片。");
                EditImage(Images.Copy(img));
            }
        }catch(Exception ex){report(ex);}
    }
    internal void EditImage(Bitmap b) {
        if(!CanEdit){b.Dispose();return;}
        restoreOnCancel=true;busy=true;Hide();OpenEditor(b,Screen.FromPoint(Cursor.Position).Bounds,null);
    }
    void OpenEditor(Bitmap frame,Rectangle desk,List<Rectangle> windows){
        try{
            Editor ed=new Editor(frame,desk,windows){TranslateOnSelect=quickTranslate&&windows!=null};
            quickTranslate=false;
            bool reading=false,restore=restoreOnCancel;
            ed.ReaderOpened=delegate{reading=true;busy=false;};
            ed.ResumeEditing=delegate{
                if(!CanEdit)return false;
                busy=true;reading=false;Hide();return true;
            };
            ed.FormClosed+=delegate{
                if(reading)return;
                busy=false;
                if(exiting)return;
                if(ed.LongImage!=null)EditImage(ed.LongImage);
                else if(ed.Pinned!=null)ShowPin(ed.Pinned,ed.PinLocation);
                else if(restore&&!ed.Finished)BeginInvoke(new Action(ShowHome));
            };
            ed.Show();ed.Activate();Native.SetForegroundWindow(ed.Handle);
        }catch{busy=false;frame.Dispose();throw;}
    }
    void ShowPin(Bitmap bmp,Point location) {
        Pinned p=new Pinned(bmp,location);
        p.Edit=EditImage;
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
        base.OnFormClosing(e);
        if(e.Cancel)return;
        exiting=true;wait.Stop();
        if(active){Native.UnregisterHotKey(Handle,currentID);active=false;}
        DisposeTray();
    }
    void DisposeTray(){
        if(tray==null)return;
        tray.Visible=false;
        var menu=tray.ContextMenuStrip;
        tray.ContextMenuStrip=null;
        tray.Icon=null; // Borrowed from the application icon cache.
        tray.Dispose();tray=null;
        if(menu!=null)menu.Dispose();
    }
    protected override void Dispose(bool disposing){
        if(disposing){exiting=true;wait.Dispose();DisposeTray();}
        base.Dispose(disposing);
    }
}
}
