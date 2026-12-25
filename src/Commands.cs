using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QingJie {
internal partial class Editor {
    ControlFont editorFont;
    void StyleEditor() {
        if(editor==null)return;
        Color ink=Chosen;
        editor.ForeColor=ink;
        editor.BackColor=ink.GetBrightness()>.63f||Mode==2?Color.FromArgb(45,51,55):Color.White;
        editorFont.Set(Math.Max(13,(10+widths[widthIndex]*4)*zoom),Mode==1);
        SizeText();
    }
    void SizeText(){
        if(editor==null)return;
        string s=editor.Text+"国";
        Size sz=TextRenderer.MeasureText(s,editor.Font,new Size(20000,20000),TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl);
        int w=Math.Min(Width-D(18),Math.Max(D(156),sz.Width+D(20)));
        int h=Math.Min(Height-D(18),Math.Max(editor.Font.Height+D(12),sz.Height+D(12)));
        Point p=View(textStart);
        editor.Bounds=new Rectangle(Art.Clamp(p.X-D(2),D(6),Width-w-D(6)),Art.Clamp(p.Y-D(2),D(6),Height-h-D(6)),w,h);
    }
    void TextAt(Point at,int index){
        editing=index;textStart=at;
        editor=new TextBox{BorderStyle=BorderStyle.FixedSingle,AcceptsReturn=true,Multiline=true,WordWrap=false,MaxLength=4096};
        editorFont=new ControlFont(editor);
        if(index>=0){
            Mark m=layers.Items[index];layers.Render(index);current=Tool.Text;marked=-1;
            editor.Text=m.Content;Mode=m.Mode;widthIndex=Math.Max(0,Array.IndexOf(widths,m.Width));
            colorIndex=Array.FindIndex(colors,c=>c.ToArgb()==m.Color.ToArgb());
            if(colorIndex<0){custom=m.Color;colorIndex=colors.Length;}
        }
        editor.TextChanged+=delegate{SizeText();};Controls.Add(editor);StyleEditor();
        editor.Focus();editor.Select(editor.TextLength,0);
        Notice("回车确认文字    ·    Shift + 回车换行    ·    Esc 取消输入");
        LayoutBar();Invalidate();
    }
    void CommitText(bool cancel=false) {
        if(editor==null)return;
        string s=editor.Text;
        Controls.Remove(editor);editor.Dispose();editor=null;editorFont=null;
        if(!cancel&&s.Trim().Length>0){
            Mark mark=new Mark{Kind=Tool.Text,A=textStart,B=textStart,Mode=Mode,Content=s,Color=Chosen,Width=widths[widthIndex]};
            layers.Change(mark,editing);marked=editing<0?layers.Items.Count-1:editing;
        }else if(editing>=0)layers.Render();
        editing=-1;status="";Focus();LayoutBar();Invalidate();
    }
    internal Bitmap Output(){return TranslatedVisible?Images.Copy(translated):Images.Copy(layers.Canvas,box);}
    void Back(){
        if(translation!=null){EndTranslation(false);return;}
        if(editor!=null){CommitText(true);return;}
        if(drag!=Dragging.None){CancelDrag();return;}
        if(current!=Tool.Move||marked!=-1){SelectTool(Tool.Move);return;}
        if(chosen&&live){
            if(layers.Items.Count>0)layers.Commit(new List<Mark>());
            chosen=false;box=Suggest(mouse);LayoutBar();Invalidate();return;
        }
        Close();
    }
    void History(bool redo) {
        if(redo)layers.Redo();else layers.Undo();
        marked=-1;LayoutBar();Invalidate();
    }
    internal Popup MoreMenu(){
        Popup m=new Popup();
        if(translation!=null){
            m.Command(originalShown?"显示译文":"显示原文",delegate{Do(Tool.Original);},"空格",glyph:Tool.Translate);
            m.Command("复制译文",delegate{Do(Tool.CopyText);},"Ctrl+Shift+C",glyph:Tool.CopyText);
            m.Command("切换翻译方向",StartTranslation,translation.FromEnglish?"中 → 英":"英 → 中",glyph:Tool.Redo);
            m.Divide();
        }
        m.Command("一键打码",delegate{Do(Tool.AutoMask);},glyph:Tool.Mosaic);
        m.Command("识别二维码",delegate{Do(Tool.Qr);},glyph:Tool.Qr);
        m.Divide();
        Popup ink=m.Group("标注工具",Tool.Pen);
        ink.Command("选择和移动",delegate{Do(Tool.Move);},"V",glyph:Tool.Move);
        ink.Command("荧光笔",delegate{Do(Tool.Highlight);},"H",glyph:Tool.Highlight);
        ink.Command("序号",delegate{Do(Tool.Step);},"N",glyph:Tool.Step);
        ink.Divide();
        ink.Command("重做",delegate{Do(Tool.Redo);},"Ctrl+Y",layers.CanRedo&&translation==null,Tool.Redo);
        ink.Command("清空标注",delegate{Do(Tool.Trash);},null,layers.Items.Count>0,Tool.Trash);
        Popup selection=m.Group("选区操作",Tool.Crop);
        selection.Command("复制中心色值",delegate{
            string code=TranslatedVisible?"#"+(translated.GetPixel(box.Width/2,box.Height/2).ToArgb()&0xFFFFFF).ToString("X6")
                :HexAt(View(new Point(box.X+box.Width/2,box.Y+box.Height/2)));
            Images.ClipText(code);Notice("已复制中心色值  "+code);
        },glyph:Tool.Color);
        selection.Command("恢复完整选区",delegate{EndTranslation(false);All();},"Ctrl+A",glyph:Tool.Full);
        if(live)selection.Command("重新框选",delegate{EndTranslation(false);SelectTool(Tool.Move);Back();},glyph:Tool.Capture);
        return m;
    }
    void Extra(){
        ButtonZone anchor=buttons.Find(b=>b.Group==0&&b.Tool==Tool.More);
        if(anchor!=null)MoreMenu().OpenAt(this,new Rectangle(anchor.Rect.X,tools.Top,anchor.Rect.Width,tools.Height));
    }
    void All(){
        box=live?Monitor(mouse):full;chosen=true;toolOrigin=mouse;
        SelectTool(Tool.Move);
    }
    void CopyColor(){
        try{string hex=HexAt(mouse);Images.ClipText(hex);Notice("已复制色值  "+hex);}
        catch(Exception e){Images.Error(this,e);}
    }
    internal void Do(Tool t) {
        if(working||!chosen)return;
        try {
            if(scrolling){ScrollAction(t);return;}
            CommitText();
            if(translation!=null){
                if(t==Tool.Original){originalShown=!originalShown;LayoutBar();Invalidate();return;}
                if(t==Tool.CopyText){Images.ClipText(translation.Plain);Notice("已复制译文");return;}
                if(t==Tool.Translate){Do(Tool.Original);return;}
                if(t==Tool.Cancel||t==Tool.Edit||t==Tool.Undo){EndTranslation(t==Tool.Edit);return;}
                if(t!=Tool.More&&t!=Tool.Save&&t!=Tool.Pin&&t!=Tool.Ok&&t!=Tool.Ocr&&t!=Tool.Qr&&t!=Tool.Long)EndTranslation(t!=Tool.Trash);
            }
            if(t==Tool.Translate){StartTranslation();return;}
            if(t==Tool.Cancel){Close();return;}
            if(t==Tool.Undo||t==Tool.Redo){History(t==Tool.Redo);return;}
            if(t==Tool.More){Extra();return;}
            if(t==Tool.Trash){layers.Commit(new List<Mark>());SelectTool(Tool.Move);return;}
            if(t==Tool.Long){
                if(!live)return;
                if(box.Height<112||box.Width<92){Notice("滚动截图需要至少 92 × 112 像素，请扩大选区");return;}
                if(layers.Items.Count>0&&MessageBox.Show(this,"长截图将重新截取选区，已有标注不会保留。拼接完成后可以继续标注。","滚动截图",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
                EndTranslation(false);BeginScroll();return;
            }
            if(t==Tool.Ocr){Review();return;}
            if(t==Tool.Qr||t==Tool.AutoMask){Recognize(t);return;}
            if(t==Tool.Face&&current==Tool.Face&&!facesExpanded){OpenFaces();return;}
            if(t==Tool.Pin){Pinned=Output();PinLocation=PointToScreen(View(box.Location));Finished=true;Close();return;}
            if(t==Tool.Ok||t==Tool.Save){
                using(Bitmap image=Output()){
                    if(t==Tool.Save){if(!Images.Save(this,image))return;}
                    if(t==Tool.Ok)Images.Clip(image);
                }
                Finished=true;Close();return;
            }
            SelectTool(t==current?Tool.Move:t);
        }catch(Exception ex){Images.Error(this,ex);}
    }
    async void StartTranslation(){
        bool? next=translation==null?(bool?)null:!translation.FromEnglish;
        await TranslateBox(next);
    }
    Tool runningTool;
    readonly Timer progress=new Timer{Interval=50};
    void BeginRead(Tool task){
        runningTool=task;working=true;marked=-1;Cursor=Cursors.WaitCursor;
        hoverReady=false;hoverTimer.Stop();noticeTimer.Stop();status="";
        progress.Start();Invalidate();
    }
    void EndRead(){
        if(IsDisposed||Disposing)return;
        working=false;runningTool=Tool.Move;progress.Stop();CursorAt(mouse);Invalidate();
    }
    internal Action ReaderOpened;
    internal Func<bool> ResumeEditing;
    async void Review(){
        SelectTool(Tool.Move);BeginRead(Tool.Ocr);
        try{
            using(Bitmap b=Images.Copy(layers.Canvas,box)){
                Reading reading=sourceLines??await Task.Run(delegate{return Recognition.ReadForTranslation(b);});
                if(IsDisposed||Disposing)return;
                if(reading.Strings.Count==0){Notice("没有识别出文字，请选择更清晰的区域");return;}
                progress.Stop();
                using(ReviewWindow view=new ReviewWindow(b,reading,translation,TranslatedVisible)){
                    var closed=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    view.FormClosed+=delegate{closed.TrySetResult(view.ReturnToEditor);};
                    view.CanResume=ResumeEditing;
                    Hide();
                    view.Show();view.Activate();
                    if(ReaderOpened!=null)ReaderOpened();
                    bool resume=await closed.Task;
                    if(IsDisposed||Disposing)return;
                    if(resume){
                        if(view.DisplayTranslation)ShowTranslation(view.CorrectedSource,view.Result);
                        else EndTranslation(false);
                    }else{Finished=true;Close();return;}
                }
            }
        }catch(Exception ex){if(!IsDisposed)Notice("提取文字失败  "+ex.GetBaseException().Message);}
        finally{
            if(!IsDisposed&&!Disposing&&!Visible){Show();Activate();}
            EndRead();
        }
    }
    async void Recognize(Tool task) {
        working=true;Cursor=Cursors.WaitCursor;
        Notice(task==Tool.AutoMask?"正在本地查找头像、昵称和号码…":"正在本地识别二维码…",true);
        try{
            string text=null;List<Rectangle> masks=null;bool used=false;
            using(Bitmap b=Output()){
                await Task.Run(delegate{
                    if(task==Tool.Qr)text=Recognition.Codes(b);
                    else masks=Recognition.Masks(b,out used);
                });
            }
            if(IsDisposed||Disposing)return;
            status="";
            if(task==Tool.AutoMask){
                ApplyMasks(masks,used);
            }else if(string.IsNullOrWhiteSpace(text))Notice("未识别到二维码，请缩小选区并保留四周白边");
            else {
                using(Readout readout=new Readout("二维码内容",text)){
                    if(readout.ShowDialog(this)==DialogResult.OK){Finished=true;Close();return;}
                }
            }
        }catch(Exception ex){if(!IsDisposed)Notice("无法完成识别  "+ex.GetBaseException().Message);}
        finally{working=false;if(!IsDisposed){CursorAt(mouse);Invalidate();}}
    }
    void ApplyMasks(List<Rectangle> masks,bool used){
        SelectTool(Tool.Mosaic);Mode=2;
        var next=new List<Mark>(layers.Items);
        foreach(Rectangle r in masks){
            Rectangle dest=r;dest.Offset(box.Location);dest=Rectangle.Intersect(dest,box);
            if(dest.Width<1||dest.Height<1)continue;
            next.Add(new Mark{Kind=Tool.Mosaic,Mode=2,A=dest.Location,B=new Point(dest.Right,dest.Bottom),Width=widths[widthIndex]});
        }
        int count=next.Count-layers.Items.Count;
        if(count>0)layers.Commit(next);
        LayoutBar();
        Notice(count==0?(used?"未发现明显隐私信息，拖动框选可补码":"文字识别不可用，可拖动框选打码"):
            "已遮挡 "+count+" 处"+(used?"":"（仅头像）")+"，请检查结果。拖动补码，选中后按 Delete 移除");
    }
    protected override void OnKeyUp(KeyEventArgs e){
        if(e.KeyCode==Keys.Space){space=false;CursorAt(mouse);}base.OnKeyUp(e);
    }
    protected override void OnDeactivate(EventArgs e){
        space=false;
        if(drag!=Dragging.None)CancelDrag();
        base.OnDeactivate(e);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys k){
        if(scrolling){ScrollKey(k);return true;}
        if(working){if(k==Keys.Escape)Close();return true;}
        if(translation!=null)return TranslateModeKey(k);
        if(editor!=null) {
            if(k==Keys.Escape){CommitText(true);return true;}
            if(k==Keys.Enter){CommitText();return true;}
            if(k==(Keys.Enter|Keys.Shift)){editor.SelectedText=Environment.NewLine;return true;}
            if(k!=(Keys.Control|Keys.S)&&k!=(Keys.Control|Keys.Enter))return base.ProcessCmdKey(ref msg,k);
        }
        if(k==Keys.Escape){if(drag!=Dragging.None)CancelDrag();else if(facesExpanded)FoldFaces();else Close();return true;}
        if(k==Keys.Space&&!live){space=true;Cursor=Cursors.Hand;return true;}
        if(drag!=Dragging.None)return base.ProcessCmdKey(ref msg,k);
        if(k==Keys.C||(!chosen&&k==(Keys.Control|Keys.C))){CopyColor();return true;}
        if(k==(Keys.Control|Keys.A)){All();return true;}
        if(k==Keys.Enter||k==(Keys.Enter|Keys.Control)){
            if(!chosen){chosen=true;toolOrigin=mouse;LayoutBar();Invalidate();AutoTranslate();}else Do(Tool.Ok);
            return true;
        }
        if(!chosen)return base.ProcessCmdKey(ref msg,k);
        if(k==(Keys.Control|Keys.C)){Do(Tool.Ok);return true;}
        if(k==(Keys.Control|Keys.Z)){Do(Tool.Undo);return true;}
        if(k==(Keys.Control|Keys.Y)||k==(Keys.Control|Keys.Shift|Keys.Z)){Do(Tool.Redo);return true;}
        if(k==(Keys.Control|Keys.S)){Do(Tool.Save);return true;}
        if(k==(Keys.Control|Keys.T)){Do(Tool.Pin);return true;}
        if(k==(Keys.Control|Keys.R)){Do(Tool.Ocr);return true;}
        if(k==(Keys.Control|Keys.Shift|Keys.T)){Do(Tool.Translate);return true;}
        if(k==Keys.L){Do(Tool.Long);return true;}
        if(k==Keys.Delete||k==Keys.Back){
            if(marked>=0){layers.Change(null,marked);marked=-1;LayoutBar();Invalidate();}
            else if(k==Keys.Back)Do(Tool.Undo);
            return true;
        }
        for(int i=0;i<letters.Length;i++)if(k==letters[i]){SelectTool(shortcuts[i]);return true;}
        Keys c=k&Keys.KeyCode;
        if(c==Keys.Left||c==Keys.Right||c==Keys.Up||c==Keys.Down){
            int step=(k&Keys.Shift)!=0?10:1;
            int dx=c==Keys.Left?-step:c==Keys.Right?step:0,dy=c==Keys.Up?-step:c==Keys.Down?step:0;
            if(marked>=0){
                Mark mark=layers.Items[marked].Clone();
                if((k&Keys.Control)!=0&&BoxHandles(mark)){
                    Rectangle bounds=Mark.Span(mark.A,mark.B);
                    mark.A=bounds.Location;mark.B=new Point(Art.Clamp(bounds.Right+dx,bounds.Left+2,box.Right),Art.Clamp(bounds.Bottom+dy,bounds.Top+2,box.Bottom));
                }else mark.Translate(dx,dy);
                layers.Change(mark,marked);
            }
            else if((k&Keys.Control)!=0){box.Width=Art.Clamp(box.Width+dx,1,full.Width-box.Left);box.Height=Art.Clamp(box.Height+dy,1,full.Height-box.Top);}
            else MoveBox(dx,dy,box);
            LayoutBar();Invalidate();return true;
        }
        return base.ProcessCmdKey(ref msg,k);
    }
}
}
