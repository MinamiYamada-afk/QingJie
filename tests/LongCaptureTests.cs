using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace QingJie {
internal partial class Editor {
    internal void RenderBarDetail(){
        Rectangle r=Rectangle.Inflate(tools,D(10),D(10));
        using(Bitmap sample=new Bitmap(r.Width,r.Height)){
            using(Graphics g=Graphics.FromImage(sample)){
                g.Clear(Color.FromArgb(164,168,171));
                g.TranslateTransform(-r.X,-r.Y);
                DrawToolbar(g);
            }
            sample.Save("build\\bar-detail.png",ImageFormat.Png);
        }
    }
    internal void RenderLong(Bitmap page,int offset,string name){
        using(Bitmap sample=new Bitmap(Width,Height)){
            using(Graphics g=Graphics.FromImage(sample)){
                OnPaint(new PaintEventArgs(g,ClientRectangle));
                // Reproduce the document visible through the real window cutout.
                g.DrawImage(page,box,new Rectangle(0,offset,box.Width,box.Height),GraphicsUnit.Pixel);
            }
            sample.Save("build\\"+name+".png",ImageFormat.Png);
        }
    }
    internal void CheckRolling(Bitmap page){
        Tests.Verify(scrolling&&buttons.Count==4&&buttons[0].Tool==Tool.Edit&&buttons[1].Tool==Tool.Save&&
            buttons[2].Tool==Tool.Cancel&&buttons[3].Tool==Tool.Ok,"The long screenshot uses four direct actions");
        Tests.Verify(Region!=null&&!Region.IsVisible(box.Left+8,box.Top+8)&&Region.IsVisible(tools.Left+8,tools.Top+8),
            "Pointer can reach the page through the selection, while tools stay clickable");
        Tests.Verify(!scrollLayout.Overlap&&preview.Left>box.Right&&preview.Bottom==box.Bottom&&tools.Top>box.Bottom,
            "Preview starts on the right and aligns to selection bottom");
        Rectangle initial=preview;
        RenderLong(page,0,"long-start");
        foreach(int offset in new[]{98,181,295,396,558,662,784,892}){
            using(Bitmap frame=Images.Copy(page,new Rectangle(0,offset,box.Width,box.Height)))AppendFrame(frame);
            Tests.Verify(stitch.Position==offset&&scrollError==null,"Stitch a document of shortcuts at "+offset);
        }
        Tests.Verify(preview.Width==initial.Width&&preview.Top<initial.Top&&preview.Bottom==initial.Bottom,
            "Thumbnail grows upward without changing width");
        RenderLong(page,892,"long-preview");
        using(Bitmap blank=new Bitmap(box.Width,box.Height)){
            AppendFrame(blank);
            Tests.Verify(scrollError!=null&&stitch.Position==892,"Failed match retains preview and warns");
        }
        using(Bitmap frame=Images.Copy(page,new Rectangle(0,784,box.Width,box.Height)))AppendFrame(frame);
        Tests.Verify(scrollError==null&&stitch.Position==784&&stitch.Image.Height==box.Height+892,"Scrolling back recovers without duplication");
        ClickTool(Tool.Edit);
        using(Bitmap result=LongImage){
            Tests.Verify(Finished&&result.Width==page.Width&&result.Height==box.Height+892,"Edit receives the full-resolution stitched image");
            using(Bitmap expected=Images.Copy(page,new Rectangle(Point.Empty,result.Size))){
                Tests.Verify(Convert.ToBase64String(Recognition.Pixels(result))==Convert.ToBase64String(Recognition.Pixels(expected)),
                    "No hint, shading, preview or controls in the result");
            }
        }
    }
}
internal partial class Tests {
    static Bitmap Guide(){
        Bitmap page=new Bitmap(760,1740,PixelFormat.Format32bppRgb);
        string[] titles={"开始截图","标注与调整","文字与翻译","保存与贴图"};
        string[] items={"框选截图","选中整个屏幕","开始滚动截图","复制取色值",
            "画矩形","画箭头","添加文字","撤销上一步",
            "提取图片中的文字","中英离线翻译","查看原文或译文","复制译文",
            "保存到本机","将图片置顶","完成并复制图片","取消截图"};
        string[] keys={"Ctrl + Alt + X","Ctrl + A","L","Ctrl + C","R","A","T","Ctrl + Z",
            "Ctrl + R","Ctrl + Shift + T","空格","Ctrl + Shift + C","Ctrl + S","Ctrl + T","Enter","Esc"};
        Color fg=Color.FromArgb(28,43,49),mint=Color.FromArgb(5,135,102);
        using(Graphics g=Graphics.FromImage(page)){
            g.Clear(Color.White);Art.Quality(g);
            Art.Fill(g,new Rectangle(22,18,716,144),12,Color.FromArgb(230,248,240));
            Art.Label(g,"截图快捷键",new Rectangle(56,40,425,54),34,fg,true,StringAlignment.Near);
            Art.Label(g,"轻截使用手册   /   Windows",new Rectangle(57,95,350,38),16,mint,false,StringAlignment.Near);
            Art.Logo(g,new Rectangle(612,47,86,86));
            for(int n=0;n<4;n++){
                int y=187+n*378;
                Art.Label(g,"0"+(n+1),new Rectangle(43,y,34,52),19,mint,true,StringAlignment.Near);
                Art.Label(g,titles[n],new Rectangle(86,y,380,52),24,fg,true,StringAlignment.Near);
                for(int j=0;j<4;j++){
                    int index=4*n+j,ry=y+64+j*69;
                    using(Pen line=new Pen(Color.FromArgb(230,235,238)))g.DrawLine(line,46,ry,714,ry);
                    Art.Label(g,items[index],new Rectangle(48,ry,365,68),18,fg,false,StringAlignment.Near);
                    int w=32+keys[index].Length*8;
                    Rectangle key=new Rectangle(712-w,ry+16,w,36);
                    Art.Fill(g,key,6,Color.FromArgb(246,248,249));Art.Stroke(g,key,6,Color.FromArgb(226,231,233));
                    Art.Label(g,keys[index],key,15,fg);
                }
            }
        }
        return page;
    }
    static Bitmap ListFrame(Bitmap page,int y){
        Bitmap b=Images.Copy(page,new Rectangle(0,y,page.Width,558));
        using(Graphics g=Graphics.FromImage(b)){
            g.FillRectangle(Brushes.DarkSlateGray,0,0,b.Width,54);
            g.FillRectangle(Brushes.WhiteSmoke,0,54,143,504);
            for(int n=64;n<558;n+=43)g.FillRectangle(Brushes.SlateBlue,15,n,96,22);
        }
        return b;
    }
    static void CheckRapidScroll(){
        using(Bitmap page=new Bitmap(762,5700,PixelFormat.Format32bppRgb)){
            using(Graphics g=Graphics.FromImage(page)){
                g.Clear(Color.White);
                for(int i=0;i<109;i++){
                    int y=i*52;
                    g.FillRectangle(i%2==0?Brushes.White:Brushes.WhiteSmoke,0,y,page.Width,52);
                    Art.Label(g,"第 "+(i+1).ToString("D3")+" 行     窗口滚动与拼接测试",new Rectangle(166,y,480,52),19,Art.Ink,false,StringAlignment.Near);
                    g.FillRectangle(Brushes.Teal,540,y+16,12+i*47%193,16);
                }
            }
            using(Bitmap first=ListFrame(page,416))
            using(Stitcher s=new Stitcher(first)){
                foreach(int y in new[]{468,572,884,1292,1656,2100,416,104,0,1656,2100,2490}){
                    using(Bitmap next=ListFrame(page,y)){
                        int before=s.Position,delta=s.Add(next);
                        Verify(delta==y-416-before&&s.Position==y-416,"Fast list scroll, fixed header and sidebar at "+y);
                    }
                }
                using(Bitmap gap=ListFrame(page,4638)){
                    Verify(s.Add(gap)==int.MinValue&&s.Position==2490-416,"Reject skipped content in a similar list");
                }
                using(Bitmap next=ListFrame(page,2617)){
                    Verify(s.Add(next)==127&&s.Size.Height==3175,"Continue from the last verified position after a gap");
                }
                Bitmap full=s.Image;
                int errors=0;
                for(int y=54;y<full.Height;y+=2)for(int x=145;x<full.Width;x+=9)
                    if(full.GetPixel(x,y)!=page.GetPixel(x,y))errors++;
                Verify(errors==0,"Both directions preserve rows across tile edges and a fixed header");
                using(Bitmap final=s.TakeImage())Verify(final.Size==s.Size,"Editing receives the exact document extent");
            }
        }
        using(Bitmap page=Page())using(Bitmap first=Viewport(page,0,false))using(Stitcher s=new Stitcher(first)){
            foreach(int y in new[]{466,915,1345})using(Bitmap next=Viewport(page,y,false))
                Verify(s.Add(next)!=int.MinValue&&s.Position==y,"Recognize a short but distinctive overlap at "+y);
            using(Bitmap far=Viewport(page,0,false))Verify(s.Add(far)==-1345&&s.Size.Height==1855,"Jump back to a known page without extra rows");
        }
    }
    static void CheckLongCapture(){
        Rectangle screen=new Rectangle(0,0,1240,770),box=new Rectangle(112,173,760,430);
        using(Bitmap guide=Guide()){
            Bitmap background=new Bitmap(screen.Width,screen.Height);
            using(Graphics g=Graphics.FromImage(background)){
                g.Clear(Color.FromArgb(244,246,247));Art.Quality(g);
                g.FillRectangle(Brushes.White,0,0,screen.Width,76);
                Art.Logo(g,new Rectangle(110,20,34,34));
                Art.Label(g,"轻截",new Rectangle(156,14,160,45),19,Art.Ink,true,StringAlignment.Near);
                Art.Label(g,"使用手册       快捷键       常见问题",new Rectangle(785,17,325,40),15,Art.Muted);
                g.DrawImageUnscaled(guide,box.Location);
                Art.Label(g,"目录",new Rectangle(938,199,180,38),19,Art.Ink,true,StringAlignment.Near);
                for(int i=0;i<4;i++)Art.Label(g,new[]{"开始截图","标注与调整","文字与翻译","保存与贴图"}[i],
                    new Rectangle(938,249+i*42,180,32),16,Art.Muted,false,StringAlignment.Near);
            }
            using(Editor ed=new Editor(background,screen,new List<Rectangle>())){
                ed.Drag(box.X,box.Y,box.Right,box.Bottom);ed.RenderSample("bar-clean");ed.RenderBarDetail();
                ed.ClickTool(Tool.Long);ed.CheckRolling(guide);
            }
        }
        ScrollLayout left=new ScrollLayout(new Rectangle(355,140,850,495),screen,1);
        Verify(left.Track.Right<355&&!left.Overlap,"Right edge switches preview to the left");
        ScrollLayout bottom=new ScrollLayout(new Rectangle(110,190,790,575),screen,1);
        Verify(bottom.Bar.Bottom<190&&!bottom.Overlap,"Bottom edge switches controls above");
        ScrollLayout wide=new ScrollLayout(new Rectangle(10,254,1220,400),screen,1);
        Verify(wide.Track.Bottom<254&&!wide.Overlap,"Wide page uses outer margin");
        ScrollLayout edge=new ScrollLayout(screen,screen,1);
        Verify(edge.Overlap&&screen.Contains(edge.Bar)&&!edge.Track.IntersectsWith(edge.Bar),"Full-screen controls use display exclusion");
        Rectangle source;
        Rectangle thumb=left.Preview(new Size(850,25000),24505,495,out source);
        Verify(left.Track.Contains(thumb)&&source.Bottom==25000&&source.Height<25000,"Very tall preview follows the bottom of the document");
        left.Preview(new Size(850,25000),0,495,out source);
        Verify(source.Top==0,"Preview can follow a return to the top");
        ScrollLayout tall=new ScrollLayout(new Rectangle(300,20,96,720),screen,1);
        tall.Preview(new Size(96,720),0,720,out source);
        Verify(source.Height==720,"A narrow first frame remains entirely visible");
        foreach(float scale in new[]{1f,1.25f,1.5f,2f}){
            Rectangle monitor=new Rectangle(-1920,-260,1920,1080);
            ScrollLayout scaled=new ScrollLayout(new Rectangle(-1750,-130,1100,635),monitor,scale);
            Verify(monitor.Contains(scaled.Bar)&&monitor.Contains(scaled.Track)&&!scaled.Overlap&&
                !scaled.Hint.IntersectsWith(scaled.Bar),"Preview and actions on offset monitor, scale "+scale);
        }
        using(Editor ed=new Editor(Demo(),new Rectangle(0,0,1250,800),new List<Rectangle>())){
            ed.Drag(102,135,785,548);ed.Do(Tool.Long);ed.ClickTool(Tool.Cancel);
            Verify(ed.LongImage==null&&!ed.Finished,"Cancel does not export a partial capture");
        }
    }
}
}
