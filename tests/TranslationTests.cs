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
                        }
                    }
                }catch(Exception ex){Console.WriteLine(ex);failed++;}
                finally{Application.ExitThread();}
            }));
            Application.Run();
        }
        Console.WriteLine("PASS "+passed+" FAIL "+failed);return failed;
    }
}
internal partial class Editor {
    internal async System.Threading.Tasks.Task TestTranslation(bool en){
        Tests.Verify(buttons.FindIndex(z=>z.Tool==Tool.Translate)==7&&buttons.FindIndex(z=>z.Tool==Tool.Ocr)==8&&buttons.FindIndex(z=>z.Tool==Tool.Long)==9,"Reference toolbar layout");
        Tests.Verify(!buttons.Exists(z=>z.Tool==Tool.Share),"Forwarding removed");
        await TranslateBox();
        if(translation==null)throw new InvalidOperationException("Translation failed: "+status);
        Console.WriteLine(sourceLines.Plain+"\n=>\n"+translation.Plain);
        Tests.Verify(translation.FromEnglish==en&&TranslatedVisible,"Automatic direction");
        Tests.Verify(Regex.IsMatch(translation.Plain,en?"[\u4e00-\u9fff]":"[a-zA-Z]{4}"),"Translation output");
        RenderSample(en?"english-chinese":"chinese-english");
        ClickTool(Tool.Original);Tests.Verify(!TranslatedVisible,"Show original");
        ClickTool(Tool.Original);Tests.Verify(TranslatedVisible,"Restore translation");
        using(Bitmap img=Output()){
            foreach(Rectangle line in sourceLines.Boxes){
                int ink=0;
                for(int y=line.Top;y<line.Bottom;y++)for(int x=line.Left;x<line.Right;x++)if(img.GetPixel(x,y).R<150)ink++;
                Tests.Verify(ink>45,"Translated text visible in preview and file");
            }
            Tests.Verify(img.Size==box.Size,"Translation cropped correctly");
            ClickTool(Tool.Edit);Tests.Verify(layers.CanUndo&&translation==null,"Apply translation and edit");
            using(Bitmap edited=Output())Tests.Verify(Convert.ToBase64String(Recognition.Pixels(img))==Convert.ToBase64String(Recognition.Pixels(edited)),"Preview matches final output");
            ClickTool(Tool.Undo);Tests.Verify(layers.Items.Count==0,"Undo translation in one step");
        }
    }
}
}
