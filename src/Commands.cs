using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QingJie {
internal partial class Editor {
    void StyleEditor() {
        if(editor==null)return;
        Color ink=Chosen;
        editor.ForeColor=ink;
        editor.BackColor=ink.GetBrightness()>.63f||Mode==2?Color.FromArgb(45,51,55):Color.White;
        editor.Font=Art.Font(Math.Max(13,(10+widths[widthIndex]*4)*zoom),Mode==1);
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
        if(index>=0){
            Mark m=layers.Items[index];layers.Render(index);current=Tool.Text;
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
        Controls.Remove(editor);editor.Dispose();editor=null;
        if(!cancel&&s.Trim().Length>0){
            Mark mark=new Mark{Kind=Tool.Text,A=textStart,B=textStart,Mode=Mode,Content=s,Color=Chosen,Width=widths[widthIndex]};
            layers.Change(mark,editing);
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
    void Extra(){
        ContextMenuStrip m=Images.Menu();
        Images.Add(m,"选择和移动    V",delegate{SelectTool(Tool.Move);});
        Images.Add(m,"荧光笔    H",delegate{SelectTool(Tool.Highlight);});
        Images.Add(m,"序号    N",delegate{SelectTool(Tool.Step);});
        Images.Add(m,"重做    Ctrl+Y",delegate{Do(Tool.Redo);},layers.CanRedo);
        m.Items.Add(new ToolStripSeparator());
        Images.Add(m,"一键打码",delegate{Do(Tool.AutoMask);});
        Images.Add(m,"识别二维码",delegate{Do(Tool.Qr);});
        Images.Add(m,"收藏到本机",delegate{Do(Tool.Star);});
        Images.Add(m,"复制并打开元宝网页版",delegate{Do(Tool.Share);});
        m.Items.Add(new ToolStripSeparator());
        Images.Add(m,"复制选区中心色值",delegate{
            string code=HexAt(View(new Point(box.X+box.Width/2,box.Y+box.Height/2)));
            Images.ClipText(code);Notice("已复制中心色值  "+code);
        });
        Images.Add(m,"恢复完整选区    Ctrl+A",All);
        Images.Add(m,"清空标注",delegate{Do(Tool.Trash);},layers.Items.Count>0);
        if(live)Images.Add(m,"重新框选",delegate{SelectTool(Tool.Move);Back();});
        m.Closed+=delegate{if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(m.Dispose));};
        m.Show(this,new Point(mouse.X,mouse.Y+D(10)));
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
            CommitText();
            if(translation!=null){
                if(t==Tool.Original){originalShown=!originalShown;LayoutBar();Invalidate();return;}
                if(t==Tool.CopyText){Images.ClipText(translation.Plain);Notice("已复制译文");return;}
                if(t==Tool.Cancel||t==Tool.Edit){EndTranslation(t==Tool.Edit);return;}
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
                Rectangle rect=box;rect.Offset(desk.Location);ScrollArea=rect;Close();return;
            }
            if(t==Tool.Ocr||t==Tool.Qr||t==Tool.AutoMask){Recognize(t);return;}
            if(t==Tool.Pin){Pinned=Output();PinLocation=PointToScreen(View(box.Location));Finished=true;Close();return;}
            if(t==Tool.Ok||t==Tool.Save||t==Tool.Star||t==Tool.Share){
                using(Bitmap image=Output()){
                    if(t==Tool.Save){if(!Images.Save(this,image))return;}
                    if(t==Tool.Star){Images.Favorite(image);Notice("已存到轻截的本地收藏");return;}
                    if(t==Tool.Share){
                        if(MessageBox.Show(this,"将复制图片并打开元宝网页版。你可以自行粘贴提问，轻截不会自动上传。","轻截",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
                        Images.Clip(image);Process.Start(new ProcessStartInfo("https://yuanbao.tencent.com/"){UseShellExecute=true});
                    }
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
    async void Recognize(Tool task) {
        working=true;Cursor=Cursors.WaitCursor;
        Notice(task==Tool.AutoMask?"正在本地查找头像、昵称和号码…":task==Tool.Ocr?"正在本地提取文字…":"正在本地识别二维码…",true);
        try{
            string text=null;List<Rectangle> masks=null;bool used=false;
            using(Bitmap b=Output()){
                await Task.Run(delegate{
                    if(task==Tool.Ocr)text=Recognition.Read(b).Plain;
                    else if(task==Tool.Qr)text=Recognition.Codes(b);
                    else masks=Recognition.Masks(b,out used);
                });
            }
            if(IsDisposed||Disposing)return;
            status="";
            if(task==Tool.AutoMask){
                if(masks.Count==0){Notice(used?"未找到明显的隐私区域，请用马赛克手动补充":"文字识别不可用，未找到头像，请手动打码");return;}
                Mark m=new Mark{Kind=Tool.AutoMask};
                foreach(Rectangle r in masks){Rectangle dest=r;dest.Offset(box.Location);m.Boxes.Add(dest);}
                layers.Change(m);SelectTool(Tool.Move);
                Notice("已遮挡 "+masks.Count+" 处"+(used?"":"（仅头像）")+"，请检查是否漏打或误打");
            }else if(string.IsNullOrWhiteSpace(text))Notice(task==Tool.Qr?"未识别到二维码，请缩小选区并保留四周白边":"没有识别出文字，请选择更清晰的区域");
            else {
                using(Readout readout=new Readout(task==Tool.Ocr?"提取文字":"二维码内容",text)){
                    if(readout.ShowDialog(this)==DialogResult.OK){Finished=true;Close();return;}
                }
            }
        }catch(Exception ex){if(!IsDisposed)Notice("无法完成识别  "+ex.GetBaseException().Message);}
        finally{working=false;if(!IsDisposed){CursorAt(mouse);Invalidate();}}
    }
    protected override void OnKeyUp(KeyEventArgs e){
        if(e.KeyCode==Keys.Space){space=false;CursorAt(mouse);}base.OnKeyUp(e);
    }
    protected override void OnDeactivate(EventArgs e){space=false;base.OnDeactivate(e);}
    protected override bool ProcessCmdKey(ref Message msg,Keys k){
        if(working){if(k==Keys.Escape)Close();return true;}
        if(translation!=null)return TranslateModeKey(k);
        if(editor!=null) {
            if(k==Keys.Escape){CommitText(true);return true;}
            if(k==Keys.Enter){CommitText();return true;}
            if(k==(Keys.Enter|Keys.Shift)){editor.SelectedText=Environment.NewLine;return true;}
            if(k!=(Keys.Control|Keys.S)&&k!=(Keys.Control|Keys.Enter))return base.ProcessCmdKey(ref msg,k);
        }
        if(k==Keys.Escape){if(drag!=Dragging.None)CancelDrag();else Close();return true;}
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
            if(marked>=0){Mark mark=layers.Items[marked].Clone();mark.Translate(dx,dy);layers.Change(mark,marked);}
            else if((k&Keys.Control)!=0){box.Width=Art.Clamp(box.Width+dx,1,full.Width-box.Left);box.Height=Art.Clamp(box.Height+dy,1,full.Height-box.Top);}
            else MoveBox(dx,dy,box);
            LayoutBar();Invalidate();return true;
        }
        return base.ProcessCmdKey(ref msg,k);
    }
}
}
