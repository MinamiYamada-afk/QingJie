using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QingJie {
internal sealed class ReviewWindow : PanelForm {
    readonly Bitmap source;
    readonly Reading lines;
    readonly Timer animation=new Timer{Interval=50};
    readonly List<ActionButton> tools=new List<ActionButton>();
    readonly int[] separators={52,145,278,371};
    internal readonly ReviewCanvas canvas=new ReviewCanvas();
    internal readonly ReviewText Body=new ReviewText();
    List<Mark> translatedRows;
    bool fromImage;
    readonly ActionButton more,minimize,maximize,close,extract,translate,pin,previous,next;
    Bitmap translated;
    string sourceText,translationText,previousText;
    int current=-1,collapsedWidth;
    bool ready;
    internal bool PanelOpen {get;private set;}
    internal bool DisplayTranslation {get;private set;}
    internal bool ReturnToEditor {get;private set;}
    internal Func<bool> CanResume;
    internal Translation Result {get;private set;}
    internal Reading CorrectedSource {get;private set;}
    internal ReviewWindow(Bitmap image,Reading reading,Translation existing=null,bool show=false):base("轻截 · 提取文字",1110,500,true){
        source=image;lines=CorrectedSource=reading;sourceText=lines.Plain;
        Rectangle work=Screen.FromPoint(Cursor.Position).WorkingArea;
        MinimumSize=new Size(Math.Min(D(590),work.Width),Math.Min(D(315),work.Height));
        Size=new Size(Math.Min(Width,work.Width),Math.Min(Height,work.Height));
        StartPosition=FormStartPosition.Manual;
        Location=new Point(work.X+(work.Width-Width)/2,work.Y+(work.Height-Height)/2);
        MaximizeBox=MinimizeBox=true;MaximizedBounds=work;
        BackColor=Color.FromArgb(237,237,237);
        canvas.Picture=source;Controls.Add(canvas);
        canvas.Pick=SelectFromImage;
        canvas.MouseUp+=delegate(object sender,MouseEventArgs e){
            if(e.Button!=MouseButtons.Right||canvas.Busy)return;
            Popup m=PanelOpen&&Body.SelectionLength>0?TextMenu():MoreMenu();
            m.OpenAt(canvas,new Rectangle(e.Location,Size.Empty),false);
        };
        Body.Multiline=true;Body.WordWrap=true;Body.ScrollBars=ScrollBars.None;
        Body.AcceptsReturn=true;
        Body.BorderStyle=BorderStyle.None;Body.BackColor=canvas.BackColor;
        Body.ForeColor=Color.FromArgb(20,20,20);BindFont(Body,13);Body.HideSelection=true;
        Body.MaxLength=int.MaxValue;Body.ShortcutsEnabled=true;
        Body.TextChanged+=delegate{Remap();UpdateScroll();};
        Body.SelectionUpdated+=delegate{
            if(!fromImage&&PanelOpen)canvas.Highlight(Body.SelectionStart,Body.SelectionLength,true);
        };
        Body.MouseDown+=delegate(object sender,MouseEventArgs e){
            if(e.Button!=MouseButtons.Right||canvas.Busy)return;
            var old=Body.ContextMenuStrip;
            Body.ContextMenuStrip=TextMenu();if(old!=null)old.Dispose();
        };
        Body.ContextMenuStrip=TextMenu();
        Controls.Add(Body);
        pin=Button(Tool.Pin,"窗口置顶",delegate{TopMost=!TopMost;RefreshBar();});
        previous=Button(Tool.Previous,"上一行",delegate{SelectLine(current-1);});
        next=Button(Tool.Next,"下一行",delegate{SelectLine(current+1);});
        Button(Tool.ZoomIn,"放大",delegate{canvas.ZoomBy(1.2f);});
        Button(Tool.ZoomOut,"缩小",delegate{canvas.ZoomBy(1/1.2f);});
        Button(Tool.ActualSize,"原始大小  1:1",delegate{canvas.ZoomBy(0);});
        Button(Tool.Rotate,"顺时针旋转",canvas.Rotate);
        Button(Tool.Edit,"返回截图编辑",delegate{
            if(!ApplyCorrections())return;
            if(CanResume!=null&&!CanResume()){
                MessageBox.Show(this,"请先完成当前截图或关闭设置。","轻截",MessageBoxButtons.OK,MessageBoxIcon.Information);return;
            }
            ReturnToEditor=true;Close();
        });
        translate=Button(Tool.Translate,"翻译图片  Ctrl+Shift+T",Translate);
        extract=Button(Tool.Extract,"显示或收起文字  Ctrl+R",TogglePanel);
        Button(Tool.Save,"保存图片  Ctrl+S",SaveImage);
        more=Button(Tool.More,"更多操作",ShowMenu);
        minimize=Button(Tool.Min,"最小化",delegate{WindowState=FormWindowState.Minimized;});
        maximize=Button(Tool.Maximize,"最大化或还原",Maximize);
        close=Button(Tool.Close,"关闭  Esc",Close);close.Danger=true;
        animation.Tick+=delegate{canvas.Invalidate(Art.ProgressArea(canvas.ClientRectangle,U));};
        PanelOpen=true;ready=true;
        if(existing!=null)Install(existing);
        SetPicture(show&&Result!=null);
    }
    ActionButton Button(Tool t,string hint,Action action){
        ActionButton b=Add(t,"",Rectangle.Empty,action,hint);
        b.Viewer=b.Bare=true;tools.Add(b);return b;
    }
    float ToolbarScale {get{return Math.Min(U,(Width-D(192))/504f);}}
    void Arrange(){
        if(!ready||WindowState==FormWindowState.Minimized)return;
        int h=D(40),side=PanelOpen?Math.Min(D(285),Width*2/5):0;
        int[] centers={26,78,118,172,212,252,305,345,398,438,478};
        float scale=ToolbarScale;
        for(int i=0;i<centers.Length;i++)
            tools[i].Bounds=new Rectangle((int)((centers[i]-18)*scale),0,(int)(36*scale),h);
        for(int i=0;i<4;i++)tools[tools.Count-1-i].Bounds=new Rectangle(Width-D(44+i*44+(i==3?7:0)),0,D(44),h);
        canvas.Bounds=new Rectangle(1,h,Width-side-2,Height-h-1);
        Body.Bounds=new Rectangle(Width-side+D(16),h+D(16),Math.Max(1,side-D(24)),Math.Max(1,Height-h-D(25)));
        Body.Visible=PanelOpen;UpdateScroll();
        maximize.Glyph=WindowState==FormWindowState.Maximized?Tool.Restore:Tool.Maximize;
        Invalidate();
    }
    void UpdateScroll(){
        if(!ready||!PanelOpen||Body.Width<10||!Body.IsHandleCreated)return;
        int height=TextRenderer.MeasureText(Body.Text,Body.Font,new Size(Body.Width,int.MaxValue),
            TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding).Height;
        ScrollBars bars=height>Body.Height-Body.Font.Height?ScrollBars.Vertical:ScrollBars.None;
        if(Body.ScrollBars!=bars){
            int offset=Body.SelectionStart,length=Body.SelectionLength;
            Body.ScrollBars=bars;Body.Select(offset,length);
        }
    }
    protected override void OnShown(EventArgs e){base.OnShown(e);UpdateScroll();canvas.Focus();}
    void RefreshBar(){
        pin.Active=TopMost;extract.Active=PanelOpen;translate.Active=DisplayTranslation||canvas.Busy;
        foreach(ActionButton btn in tools){
            btn.Enabled=!canvas.Busy||btn==close||btn==minimize||btn==maximize||btn==pin;
            btn.Invalidate();
        }
        previous.Enabled=next.Enabled=PanelOpen&&!canvas.Busy&&lines.Boxes.Count>1;
        Tip.SetToolTip(translate,DisplayTranslation?"显示原图  Ctrl+Shift+T":"翻译图片  Ctrl+Shift+T");
        Body.ReadOnly=canvas.Busy;
        Text=DisplayTranslation?"轻截 · 图片翻译":"轻截 · 提取文字";
    }
    void Maximize(){
        if(WindowState==FormWindowState.Normal)MaximizedBounds=Screen.FromControl(this).WorkingArea;
        WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;
    }
    protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);Arrange();}
    protected override void ResizeForDpi(float previous,Rectangle suggested){
        if(!ready||previous<=0)return;
        float ratio=U/previous;
        collapsedWidth=(int)Math.Round(collapsedWidth*ratio);
        if(suggested.IsEmpty)suggested=new Rectangle(Location,new Size((int)Math.Round(Width*ratio),(int)Math.Round(Height*ratio)));
        Rectangle work=Screen.FromRectangle(suggested).WorkingArea;
        MaximizedBounds=work;
        MinimumSize=new Size(Math.Min(D(590),work.Width),Math.Min(D(315),work.Height));
        if(WindowState==FormWindowState.Normal){
            int w=Math.Min(work.Width,Math.Max(MinimumSize.Width,suggested.Width));
            int h=Math.Min(work.Height,Math.Max(MinimumSize.Height,suggested.Height));
            Bounds=new Rectangle(Art.Clamp(suggested.X,work.Left,work.Right-w),Art.Clamp(suggested.Y,work.Top,work.Bottom-h),w,h);
        }
        Arrange();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);if(!ready)return;
        Graphics g=e.Graphics;int h=D(40);
        using(Brush b=new SolidBrush(canvas.BackColor))g.FillRectangle(b,0,h,Width,Height-h);
        using(Pen p=new Pen(Color.FromArgb(214,214,214))){
            foreach(int x in separators){int at=(int)(x*ToolbarScale);g.DrawLine(p,at,D(11),at,D(29));}
            g.DrawLine(p,Width-D(157),D(11),Width-D(157),D(29));
            p.Color=Color.FromArgb(233,233,233);
            if(PanelOpen)g.DrawLine(p,canvas.Right,h,canvas.Right,Height);
            g.DrawLine(p,0,h-1,Width,h-1);
        }
        Art.Quality(g);Art.Stroke(g,new Rectangle(0,0,Width-1,Height-1),D(8),Color.FromArgb(195,195,195));
    }
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if(!ready||m.Msg!=0x84||m.Result!=(IntPtr)1)return;
        Point p=PointToClient(new Point(unchecked((int)m.LParam.ToInt64())));
        if(WindowState==FormWindowState.Normal){
            bool l=p.X<D(5),r=p.X>=Width-D(5),t=p.Y<D(4),b=p.Y>=Height-D(5);
            if(l||r||t||b){m.Result=(IntPtr)(t?(l?13:r?14:12):b?(l?16:r?17:15):l?10:11);return;}
        }
        if(p.Y<D(40))m.Result=(IntPtr)2;
    }
    void Remap(){
        canvas.Document=PanelOpen?new TextSelection(lines,Body.Text,DisplayTranslation?translatedRows:null):null;
        canvas.Highlight(0,0,false);
    }
    void SelectFromImage(int start,int length){
        if(!PanelOpen||canvas.Busy)return;
        fromImage=true;
        try{
            Body.Select(start,length);
            if(length>0)Body.ScrollToCaret();
            Body.Invalidate();
            canvas.Highlight(start,length,false);
        }finally{fromImage=false;}
    }
    internal void TogglePanel(){
        if(canvas.Busy)return;
        Rectangle work=Screen.FromControl(this).WorkingArea;
        if(WindowState==FormWindowState.Normal){
            if(PanelOpen){
                collapsedWidth=Math.Min(Width-MinimumSize.Width,Width-canvas.Width-2);
                PanelOpen=false;Width-=collapsedWidth;
            }else{
                PanelOpen=true;Width=Math.Min(Width+collapsedWidth,work.Width);
                Left=Math.Max(work.Left,Math.Min(Left,work.Right-Width));
            }
        }else PanelOpen=!PanelOpen;
        if(!PanelOpen){canvas.Focus();Body.Select(0,0);}
        Remap();Arrange();RefreshBar();
    }
    internal void SelectLine(int index){
        string[] rows=Body.Lines;
        if(rows.Length==0)return;
        current=index<0?rows.Length-1:index%rows.Length;
        int offset=0;
        for(int i=0;i<current;i++)offset+=rows[i].Length+Environment.NewLine.Length;
        Body.Focus();Body.Select(offset,rows[current].Length);Body.ScrollToCaret();
        canvas.Highlight(offset,rows[current].Length,true);
    }
    void Install(Translation result){
        Bitmap output=Images.Copy(source);
        try{translatedRows=Editor.PaintTranslation(output,lines,result,Point.Empty);}
        catch{output.Dispose();throw;}
        if(translated!=null)translated.Dispose();
        translated=output;Result=result;translationText=result.Plain;
    }
    void SetPicture(bool translatedView){
        DisplayTranslation=translatedView;previousText=null;
        canvas.Picture=translatedView?translated:source;
        Body.Text=translatedView?translationText:sourceText;
        Body.Select(0,0);current=-1;Remap();
        Arrange();RefreshBar();
    }
    void Busy(bool state){
        canvas.Busy=state;Body.ContextMenuStrip.Enabled=!state;animation.Enabled=state;canvas.Invalidate();RefreshBar();
    }
    async void Translate(){
        try{await SwitchTranslation();}
        catch(OperationCanceledException){}
        catch(Exception ex){if(!IsDisposed)Images.Error(this,ex);}
    }
    internal async Task SwitchTranslation(){
        if(canvas.Busy)return;
        if(DisplayTranslation){
            translationText=Body.Text;
            if(Body.Lines.Length==lines.Boxes.Count)ApplyCorrections();
            SetPicture(false);return;
        }
        string input=Body.Text;
        string[] rows=Body.Lines;
        if(Result==null||input!=sourceText){
            if(rows.Length!=lines.Boxes.Count){
                if(!PanelOpen)TogglePanel();
                throw new InvalidOperationException("校对后行数与原图不一致，无法逐行覆盖。请在文字栏右键选择翻译文字，或恢复原行数。");
            }
            Busy(true);
            try{
                Translation result=await Offline.Run(this,rows,null,lines.Boxes);
                if(IsDisposed||Disposing)return;
                Install(result);
                CorrectedSource=lines.WithText(rows);
            }finally{if(!IsDisposed&&!Disposing)Busy(false);}
        }
        sourceText=input;SetPicture(true);
        if(PanelOpen)TogglePanel();
    }
    string Chosen(){return Body.SelectionLength>0?Body.SelectedText:Body.Text;}
    void CopyText(){Images.ClipText(Chosen());}
    internal bool ApplyCorrections(){
        if(!DisplayTranslation||Body.Text==Result.Plain)return true;
        string[] rows=Body.Lines;
        if(rows.Length!=lines.Boxes.Count){
            if(!PanelOpen)TogglePanel();
            MessageBox.Show(this,"译文行数与原图不一致，请恢复原行数，或单独保存文字。","轻截",MessageBoxButtons.OK,MessageBoxIcon.Information);
            return false;
        }
        Install(new Translation{Lines=rows,FromEnglish=Result.FromEnglish});
        canvas.Picture=translated;Remap();canvas.Invalidate();
        return true;
    }
    void CopyImage(){if(ApplyCorrections())using(Bitmap b=canvas.Export())Images.Clip(b);}
    void SaveImage(){if(ApplyCorrections())using(Bitmap b=canvas.Export())Images.Save(this,b);}
    void SaveText(){
        using(SaveFileDialog d=new SaveFileDialog{FileName=Images.Stamp,DefaultExt="txt",Filter="文本|*.txt",RestoreDirectory=true})
            if(d.ShowDialog(this)==DialogResult.OK)File.WriteAllText(d.FileName,Body.Text,System.Text.Encoding.UTF8);
    }
    async void TranslateSelected(){
        string s=Chosen();if(string.IsNullOrWhiteSpace(s))return;
        int offset=Body.SelectionLength==0?0:Body.SelectionStart;
        string text=Body.Text;
        Busy(true);
        try{
            Translation result=await Offline.Run(this,s.Split('\n'));
            if(!IsDisposed&&Visible){
                previousText=text;Body.Text=text.Remove(offset,s.Length).Insert(offset,result.Plain);
                Body.Focus();Body.Select(offset,result.Plain.Length);Body.ScrollToCaret();
            }
        }catch(OperationCanceledException){}
        catch(Exception ex){if(!IsDisposed)Images.Error(this,ex);}
        finally{if(!IsDisposed)Busy(false);}
    }
    void Web(){
        if(MessageBox.Show(this,"将复制文字并打开必应翻译。请自行粘贴，轻截不会自动提交。","轻截",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        CopyText();Process.Start(new ProcessStartInfo("https://www.bing.com/translator"){UseShellExecute=true});
    }
    Popup TextMenu(){
        Popup m=new Popup();
        m.Command("复制文字",CopyText,"Ctrl+C",glyph:Tool.CopyText);
        m.Command("保存文本",SaveText,"Ctrl+Shift+S",glyph:Tool.Save);
        m.Command(Body.SelectionLength>0?"翻译选中文字":"翻译全部文字",TranslateSelected,glyph:Tool.Translate);
        if(previousText!=null)m.Command("还原文字",delegate{Body.Text=previousText;previousText=null;},glyph:Tool.Undo);
        m.Command("网页翻译",Web,glyph:Tool.Full);return m;
    }
    internal Popup MoreMenu(){
        Popup m=PanelOpen?TextMenu():new Popup();
        if(PanelOpen)m.Divide();
        m.Command("复制图片",CopyImage,PanelOpen?null:"Ctrl+C",glyph:Tool.CopyText);
        m.Command("适应窗口",canvas.Fit,"Ctrl+0",glyph:Tool.ActualSize);
        return m;
    }
    void ShowMenu(){MoreMenu().OpenAt(this,more.Bounds);}
    protected override bool ProcessCmdKey(ref Message m,Keys key){
        try{
            if(key==Keys.Escape){Close();return true;}
            if(canvas.Busy)return true;
            if(key==(Keys.Control|Keys.R)){TogglePanel();return true;}
            if(key==(Keys.Control|Keys.Shift|Keys.T)){Translate();return true;}
            if(key==(Keys.Control|Keys.S)){SaveImage();return true;}
            if(key==(Keys.Control|Keys.Shift|Keys.S)){SaveText();return true;}
            if(key==(Keys.Control|Keys.C)){if(PanelOpen)CopyText();else CopyImage();return true;}
            if(key==(Keys.Control|Keys.A)&&PanelOpen){Body.Focus();Body.SelectAll();return true;}
            if(key==(Keys.Control|Keys.D0)){canvas.Fit();return true;}
        }catch(Exception ex){Images.Error(this,ex);return true;}
        return base.ProcessCmdKey(ref m,key);
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            ready=false;Body.SelectionUpdated=null;
            canvas.Pick=null;canvas.Document=null;canvas.Picture=null;
            animation.Dispose();
            if(Body.ContextMenuStrip!=null)Body.ContextMenuStrip.Dispose();
            if(translated!=null)translated.Dispose();
        }
        base.Dispose(disposing);
    }
}
}
