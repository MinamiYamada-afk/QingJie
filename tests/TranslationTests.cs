using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace QingJie {
internal partial class Tests {
    static int TranslateTest(){
        Offline.CacheRoot=Path.GetFullPath("build\\test-translator");
        using(Form host=new Form()){
            IntPtr h=host.Handle;
            host.BeginInvoke(new Action(async delegate{
                try {
                    foreach(bool en in new[]{true,false}){
                        Bitmap picture=new Bitmap(1120,600,PixelFormat.Format32bppRgb);
                        using(Graphics g=Graphics.FromImage(picture)){
                            g.Clear(Color.FromArgb(231,235,236));Art.Quality(g);
                            Art.Fill(g,new Rectangle(110,60,900,408),10,Color.White);
                            Art.Label(g,en?"Project update":"项目进度",new Rectangle(178,117,740,82),35,Art.Ink,true,StringAlignment.Near);
                            Art.Label(g,en?"The meeting starts at nine tomorrow.":"明天上午九点开会。",new Rectangle(180,220,735,56),26,Art.Ink,false,StringAlignment.Near);
                            Art.Label(g,en?"Please save your changes before closing this window.":"请在关闭窗口前保存文件。",new Rectangle(180,286,770,52),25,Art.Ink,false,StringAlignment.Near);
                        }
                        using(Editor ed=new Editor(picture,new Rectangle(0,0,1120,600),new List<Rectangle>())){
                            ed.Drag(135,86,987,433);
                            if(en)ed.RenderSample("native-toolbar");
                            IntPtr windowHandle=ed.Handle;
                            await ed.TestTranslation(en);
                            if(en)await ed.TestReviewFlow();
                        }
                    }
                    await CheckTranslationQuality(host);
                }catch(Exception ex){Console.WriteLine(ex);failed++;}
                finally{Application.ExitThread();}
            }));
            Application.Run();
        }
        Console.WriteLine("PASS "+passed+" FAIL "+failed);return failed;
    }
}
internal partial class Editor {
    internal async System.Threading.Tasks.Task TestReviewFlow(){
        int stage=0;DateTime deadline=DateTime.UtcNow.AddSeconds(60);
        bool released=false,resumed=false;
        ReaderOpened=delegate{released=true;};
        ResumeEditing=delegate{resumed=released;return true;};
        SelectTool(Tool.Move);
        using(Timer watch=new Timer{Interval=100}){
            watch.Tick+=delegate{
                ReviewWindow viewer=null;
                foreach(Form f in Application.OpenForms)if(f is ReviewWindow)viewer=(ReviewWindow)f;
                if(viewer==null||!viewer.Visible)return;
                if(DateTime.UtcNow>deadline){watch.Stop();viewer.Close();return;}
                var buttons=new List<ActionButton>();
                foreach(Control c in viewer.Controls)if(c is ActionButton)buttons.Add((ActionButton)c);
                if(stage==0){
                    Tests.Verify(!Visible&&viewer.PanelOpen&&viewer.Body.Visible&&viewer.Body.Text.Length>0,"Open the viewer from editor OCR");
                    stage=1;buttons.Find(c=>c.Glyph==Tool.Translate).PerformClick();
                }else if(stage==1&&viewer.DisplayTranslation){
                    Tests.Verify(!viewer.PanelOpen&&!viewer.Body.Visible,"Translated picture expands to the viewer");
                    stage=2;buttons.Find(c=>c.Glyph==Tool.Extract).PerformClick();
                }else if(stage==2){
                    Tests.Verify(viewer.PanelOpen&&viewer.Body.Visible&&viewer.Body.Text.Contains(viewer.Result.Lines[0]),"Reopen text on a live translated image");
                    stage=3;watch.Stop();buttons.Find(c=>c.Glyph==Tool.Edit).PerformClick();
                }
            };
            watch.Start();ClickTool(Tool.Ocr);
            while(working&&DateTime.UtcNow<=deadline)await System.Threading.Tasks.Task.Delay(60);
        }
        Tests.Verify(stage==3&&!working&&Visible&&TranslatedVisible&&!IsDisposed,"Return to editing the translated capture");
        Tests.Verify(released&&resumed,"A viewer releases capture until the user goes back to edit");
        Hide();
    }
    internal async System.Threading.Tasks.Task TestTranslation(bool en){
        Tests.Verify(buttons.FindIndex(z=>z.Tool==Tool.Translate)==7&&buttons.FindIndex(z=>z.Tool==Tool.Ocr)==8&&buttons.FindIndex(z=>z.Tool==Tool.Long)==9,"Reference toolbar layout");
        Tests.Verify(buttons.Count==16&&buttons[13].Tool==Tool.More,"Compact menu in main toolbar");
        await TranslateBox();
        if(translation==null)throw new InvalidOperationException("Translation failed: "+status);
        Console.WriteLine(sourceLines.Plain+"\n=>\n"+translation.Plain);
        Tests.Verify(translation.FromEnglish==en&&TranslatedVisible,"Automatic direction");
        Tests.Verify(Regex.IsMatch(translation.Plain,en?"[\u4e00-\u9fff]":"[a-zA-Z]{4}"),"Translation output");
        if(!en){
            Tests.Verify(sourceLines.Strings[0]=="项目进度"&&sourceLines.Plain.Contains("关闭窗口"),"Chinese heading and window glyphs");
            Tests.Verify(Regex.IsMatch(translation.Lines[0],"project",RegexOptions.IgnoreCase)&&Regex.IsMatch(translation.Lines[0],"progress",RegexOptions.IgnoreCase),"Project progress keeps both key terms");
        }
        RenderSample(en?"english-chinese":"chinese-english");
        Tests.Verify(buttons.Count==16&&buttons[7].Tool==Tool.Translate&&buttons[8].Tool==Tool.Ocr,"All tools remain after translation");
        ClickTool(Tool.Translate);Tests.Verify(!TranslatedVisible,"Show original");
        TranslateModeKey(Keys.Space);Tests.Verify(TranslatedVisible,"Restore translation");
        using(Bitmap sample=Images.Copy(layers.Canvas,box))
        using(ReviewWindow reader=new ReviewWindow(sample,sourceLines)){
            IntPtr created=reader.Handle;
            Tests.Verify(reader.PanelOpen&&reader.Body.Text.Contains(sourceLines.Strings[0]),"Extracted original lines");
            if(en)Tests.ViewSnapshot(reader,"viewer-ocr");
            var page=reader.canvas;
            var row=page.Document.Rows[0];
            int end=en?7:2;
            page.DragText(page.Project(row.X[0],row.Box.Top+5),page.Project(row.X[end],row.Box.Top+5));
            Tests.Verify(reader.Body.SelectedText==sourceLines.Strings[0].Substring(0,end),"Select text from real OCR word boxes");
            await reader.SwitchTranslation();
            Tests.Verify(reader.DisplayTranslation&&!reader.PanelOpen&&reader.Result.Plain==translation.Plain,"Translate and collapse text sidebar");
            if(en)Tests.ViewSnapshot(reader,"viewer-translation");
            reader.TogglePanel();
            Tests.Verify(reader.PanelOpen&&reader.Body.Text.Contains(translation.Lines[0]),"Reopen OCR on translated image");
            if(en)Tests.ViewSnapshot(reader,"viewer-translated-ocr");
            row=page.Document.Rows[0];
            page.DragText(page.Project(row.X[2],row.Box.Top+5),page.Project(row.X[0],row.Box.Top+5));
            Tests.Verify(reader.Body.SelectedText==translation.Lines[0].Substring(0,2),"Reverse select on translated overlay");
            await reader.SwitchTranslation();
            Tests.Verify(!reader.DisplayTranslation&&reader.Body.Text.Contains(sourceLines.Strings[0]),"Non-destructive switch to original");
        }
        using(Bitmap img=Output()){
            foreach(Rectangle line in sourceLines.Boxes){
                int ink=0;
                for(int y=line.Top;y<line.Bottom;y++)for(int x=line.Left;x<line.Right;x++)if(img.GetPixel(x,y).R<150)ink++;
                Tests.Verify(ink>45,"Translated text visible in preview and file");
            }
            Tests.Verify(img.Size==box.Size,"Translation cropped correctly");
            ClickTool(Tool.Box);Tests.Verify(current==Tool.Box&&layers.CanUndo&&translation==null,"Apply translation and edit");
            using(Bitmap edited=Output())Tests.Verify(Convert.ToBase64String(Recognition.Pixels(img))==Convert.ToBase64String(Recognition.Pixels(edited)),"Preview matches final output");
            ClickTool(Tool.Undo);Tests.Verify(layers.Items.Count==0,"Undo translation in one step");
        }
    }
}
}
