using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Windows.Forms;

namespace QingJie {
internal sealed partial class ReviewCanvas {
    internal Point Project(float x,float y){
        PointF[] p={new PointF(x,y)};
        using(var m=Placement())m.TransformPoints(p);
        return Point.Round(p[0]);
    }
    internal void DragText(Point a,Point b){
        OnMouseMove(new MouseEventArgs(MouseButtons.None,0,a.X,a.Y,0));
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,a.X,a.Y,0));
        OnMouseMove(new MouseEventArgs(MouseButtons.Left,1,b.X,b.Y,0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,b.X,b.Y,0));
    }
}
internal partial class Tests {
    internal static void ViewSnapshot(Form view,string name){Snapshot(view,name);}
    internal static void MenuSnapshot(Popup menu,string name){
        IntPtr h=menu.Handle;menu.Size=menu.GetPreferredSize(Size.Empty);menu.PerformLayout();
        using(Bitmap b=new Bitmap(menu.Width,menu.Height)){
            menu.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
            b.Save("build\\"+name+".png",ImageFormat.Png);
        }
    }
    static Bitmap MenuState(Popup menu,int selected,string name){
        menu.Items[selected].Select();
        Bitmap b=new Bitmap(menu.Width,menu.Height);
        menu.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
        if(name!=null)b.Save("build\\"+name+".png",ImageFormat.Png);
        return b;
    }
    internal static void CheckHover(Popup menu,int hover,int other,string label){
        using(Bitmap before=MenuState(menu,other,null))
        using(Bitmap after=MenuState(menu,hover,"hover-"+label)){
            ToolStripItem row=menu.Items[hover];
            Rectangle r=row.Bounds;
            int changed=0,ink=0;
            for(int x=r.Left+(int)(40*Art.Scale());x<r.Right-7;x++)
            for(int y=r.Top+2;y<r.Bottom-2;y++){
                Color a=before.GetPixel(x,y),b=after.GetPixel(x,y);
                // A different hover background changes antialiased pixels by at most 14 levels.
                if(a.G<180)ink++;
                if(Math.Abs(a.G-b.G)>16||Math.Abs(a.R-b.R)>16||Math.Abs(a.B-b.B)>16)changed++;
            }
            Verify(row.Selected&&ink>10&&before.GetPixel(r.Left+8,r.Top+r.Height/2)!=after.GetPixel(r.Left+8,r.Top+r.Height/2),"Actual menu hover rendered "+label);
            Verify(changed==0,"Stable glyphs on hover "+label+" (changed "+changed+" pixels)");
        }
    }
    static Bitmap Example(){
        Bitmap page=new Bitmap(1100,765,PixelFormat.Format32bppRgb);
        using(Graphics g=Graphics.FromImage(page)){
            g.Clear(Color.FromArgb(229,231,233));Art.Quality(g);
            Art.Fill(g,new Rectangle(86,12,942,720),14,Color.White);
            Art.Label(g,"迭代周报",new Rectangle(132,55,760,48),31,Art.Ink,true,StringAlignment.Near);
            Art.Label(g,"本周已完成 21 项工作，还有 4 项待评审。",new Rectangle(134,110,750,36),19,Art.Muted,false,StringAlignment.Near);
            Art.Fill(g,new Rectangle(136,177,826,12),6,Art.Border);
            Art.Fill(g,new Rectangle(136,177,692,12),6,Art.Bright);
            Art.Label(g,"完成率   84%",new Rectangle(134,211,640,32),18,Art.Ink,false,StringAlignment.Near);
        }
        return page;
    }
    static void CheckTextSelection(){
        using(Bitmap image=new Bitmap(669,262)){
            Reading read=new Reading();
            string[] text={"会议纪要","项目组今天已经完成界面校对，明天上午安排下一轮测试。","共整理 109 张表情，另有 7 个问题待确认。","下周五前完成验证。"};
            using(Graphics g=Graphics.FromImage(image)){
                g.Clear(Color.White);Art.Quality(g);
                for(int i=0;i<text.Length;i++){
                    int y=27+i*54;int size=i==0?25:18;
                    List<WordBox> words=new List<WordBox>();int x=28;
                    using(Font font=Art.Font(size,i==0)){
                        foreach(char ch in text[i]){
                            int w=(int)Math.Round(g.MeasureString(ch.ToString(),font,PointF.Empty,StringFormat.GenericTypographic).Width);
                            if(ch==' ')w=6;
                            g.DrawString(ch.ToString(),font,Brushes.Black,x,y,StringFormat.GenericTypographic);
                            if(ch!=' ')words.Add(new WordBox{Text=ch.ToString(),Box=new Rectangle(x,y+2,w,size+2)});
                            x+=w;
                        }
                    }
                    read.Strings.Add(text[i]);read.Words.Add(words);read.Boxes.Add(new Rectangle(28,y+2,x-28,size+2));
                }
            }
            using(ReviewWindow view=new ReviewWindow(image,read)){
                IntPtr h=view.Handle;IntPtr b=view.Body.Handle;
                ReviewCanvas c=view.canvas;IntPtr ch=c.Handle;
                var row=c.Document.Rows[1];
                Point left=c.Project(row.X[7],93),right=c.Project(row.X[13],93);
                c.DragText(left,right);
                Verify(view.Body.SelectedText==text[1].Substring(7,6)&&c.Highlights.Count==1,"Drag over six characters in a wrapped OCR line");
                ViewSnapshot(view,"select-text");
                c.DragText(right,left);
                Verify(view.Body.SelectedText==text[1].Substring(7,6),"Reverse drag selects the same text");
                var last=c.Document.Rows[2];
                c.DragText(c.Project(row.X[18],94),c.Project(last.X[7],148));
                Verify(view.Body.SelectedText==text[1].Substring(18)+Environment.NewLine+text[2].Substring(0,7)&&c.Highlights.Count==2,"Mixed-language multiline selection");
                ViewSnapshot(view,"select-multiple");
                c.DragText(c.Project(620,239),c.Project(624,235));
                Verify(view.Body.SelectionLength==0&&c.Highlights.Count==0,"Blank space clears selection");
                c.Rotate();c.ZoomBy(1.15f);
                c.DragText(c.Project(last.X[7],148),c.Project(last.X[4],148));
                Verify(view.Body.SelectedText=="109","Character selection after rotating and zooming");
                view.Body.Select(row.Start+3,4);view.Body.RefreshSelection();
                Verify(c.Highlights.Count==1&&Math.Abs(c.Highlights[0].X-row.X[3])<.1,"Right panel selection links to picture");
                view.Body.Text+="\r\n追加校对内容";
                Verify(c.Document.Rows.Count==0&&c.Highlights.Count==0,"No stale mapping after manual paragraph edits");
            }
        }
    }
    static void CheckFeatures(){
        CheckTextSelection();
        using(Editor ed=new Editor(Example(),new Rectangle(0,0,1100,765),new List<Rectangle>())){
            ed.Drag(110,34,990,261);ed.ClickTool(Tool.Box);ed.Drag(128,204,260,248);
            ed.RenderSample("adjust-demo");ed.Do(Tool.Undo);
            ed.ClickTool(Tool.Face);ed.RenderSample("faces-demo");
        }
        using(Home launcher=new Home(Path.GetFullPath("build\\feature-prefs.ini")))
        using(Popup tray=launcher.TrayMenu()){
            Verify(tray.Items.Count==8&&tray.Items[0].Text=="开始截图"&&tray.Items[7].Text=="退出轻截","Tray groups");
            MenuSnapshot(tray,"tray-menu");
            CheckHover(tray,0,2,"tray");CheckHover(tray,2,4,"delay");CheckHover(tray,5,7,"settings");
            Verify(tray.Width>=230&&tray.Items[0].Width>=230,"Tray shortcut and text fit the menu");
        }
        using(Editor ed=new Editor(Demo(),new Rectangle(0,0,1250,800),new List<Rectangle>())){
            ed.Drag(300,80,1050,400);ed.CheckAdjustments();ed.CheckMaskCorrections();
        }
        using(Editor ed=new Editor(Demo(),new Rectangle(0,0,1250,800),new List<Rectangle>())){
            ed.Drag(300,50,1050,290);ed.CheckStickers();
        }
        using(Editor ed=new Editor(Demo(),new Rectangle(0,0,700,420),new List<Rectangle>())){
            ed.Drag(50,10,560,110);ed.CheckCompactGrid();
        }
        using(Bitmap sheet=new Bitmap(880,484,PixelFormat.Format32bppRgb))
        using(Graphics g=Graphics.FromImage(sheet)){
            g.Clear(Color.White);g.FillRectangle(Brushes.Black,440,0,440,sheet.Height);
            int verified=0;
            for(int id=0;id<Stickers.Names.Length;id++){
                int x=id%10*44+2,y=id/10*44+2;
                foreach(int shift in new[]{0,440})Stickers.Draw(g,new Rectangle(x+shift,y,40,40),id);
                if(sheet.GetPixel(x,y).R>245&&sheet.GetPixel(x+440,y).R<10)verified++;
            }
            Verify(verified==109&&Stickers.Names.Length==109,"Transparent edges on all 109 built-in stickers");
            sheet.Save("build\\sticker-proof.png",ImageFormat.Png);
        }
        using(Bitmap b=new Bitmap(538,200)){
            Reading data=new Reading();
            using(Graphics g=Graphics.FromImage(b)){
                g.Clear(Color.White);
                string[] text={"Project update","The meeting starts at nine tomorrow.","Please save your changes before closing this window."};
                for(int i=0;i<text.Length;i++){
                    Rectangle r=new Rectangle(24,new[]{20,90,138}[i],new[]{203,346,482}[i],new[]{32,24,23}[i]);
                    data.Strings.Add(text[i]);data.Boxes.Add(r);
                    Art.Label(g,text[i],new Rectangle(r.Left,r.Top,490,r.Height),i==0?26:18,Art.Ink,i==0,StringAlignment.Near);
                }
            }
            using(ReviewWindow view=new ReviewWindow(b,data)){
                ViewSnapshot(view,"read-original");
                view.SelectLine(1);Verify(view.Body.SelectedText==data.Strings[1],"Navigate OCR rows without hard wraps");
                view.Body.Text="校对文字";view.TogglePanel();view.TogglePanel();
                Verify(view.Body.Text=="校对文字","Retain manual changes while toggling sidebar");
                using(Popup menu=view.MoreMenu()){MenuSnapshot(menu,"review-menu");CheckHover(menu,1,3,"review");}
            }
            using(ReviewCanvas canvas=new ReviewCanvas{Picture=b,Size=new Size(700,300)}){
                canvas.ZoomBy(0);Verify(canvas.Zoom==1,"1:1 zoom");canvas.Rotate();
                using(Bitmap rotated=canvas.Export())Verify(rotated.Size==new Size(200,538)&&b.Size==new Size(538,200),"Rotate exported image without changing source");
            }
        }
    }
}
internal partial class Editor {
    internal void CheckAdjustments(){
        using(Popup m=MoreMenu()){
            Tests.Verify(m.Items.Count==5&&m.Items[0].Text=="一键打码"&&m.Items[1].Text=="识别二维码","Compact grouped menu");
            Tests.MenuSnapshot(m,"capture-menu");Tests.CheckHover(m,3,0,"submenu");
        }
        ClickTool(Tool.Box);Drag(410,143,580,255);
        Tests.Verify(marked==0&&GripPoints(layers.Items[0]).Length==8,"Draw and immediately select box");
        RenderSample("shape-selected");
        Drag(580,255,630,285);
        Tests.Verify(layers.Items.Count==1&&layers.Items[0].B==new Point(630,285),"Resize box by corner");
        Drag(410,214,390,222);
        Tests.Verify(layers.Items[0].A==new Point(390,143)&&layers.Items[0].B==new Point(630,285),"Midpoint adjusts one edge");
        Drag(500,200,515,210);
        Tests.Verify(layers.Items[0].A==new Point(405,153)&&layers.Items[0].B==new Point(645,295),"Move selected rectangle");
        Press(buttons.Find(z=>z.Group==2&&z.Value==4));Press(buttons.Find(z=>z.Group==1&&z.Value==2));
        Tests.Verify(layers.Items[0].Color==colors[4]&&layers.Items[0].Width==7,"Restyle selected shape");
        using(Bitmap output=Output())Tests.Verify(output.GetPixel(225,73).ToArgb()==colors[4].ToArgb(),"No grips in exported pixels");
        Do(Tool.Undo);Tests.Verify(layers.Items[0].Width==4,"Undo one style change");
        Do(Tool.Redo);Tests.Verify(layers.Items[0].Width==7,"Redo style");
        ClickTool(Tool.Oval);Drag(900,330,706,166);Drag(803,166,803,129);
        Tests.Verify(layers.Items.Count==2&&layers.Items[1].A.Y==129,"Resize reverse-drawn oval");
        ClickTool(Tool.Arrow);Drag(776,201,854,236);Drag(854,236,876,288);
        Tests.Verify(layers.Items.Count==3&&layers.Items[2].B==new Point(876,288),"Adjust arrow endpoint");
        ClickTool(Tool.Mosaic);Tests.Verify(buttons.Exists(z=>z.Group==9)&&BarFits(),"Automatic masking available in mosaic palette");SetMode(1);Drag(700,177,842,279);Drag(842,279,865,298);
        Tests.Verify(layers.Items.Count==4&&layers.Items[3].B==new Point(865,298),"Resize mosaic");
        Mouse(865,298,0);Mouse(800,200,1);CancelDrag();
        Tests.Verify(layers.Items[3].B==new Point(865,298)&&layers.Items.Count==4,"Cancel adjustments without committing");
    }
    internal void CheckMaskCorrections(){
        int count=layers.Items.Count;
        ApplyMasks(new List<Rectangle>{new Rectangle(20,10,50,50),new Rectangle(91,38,169,18)},true);
        Tests.Verify(layers.Items.Count==count+2&&Mode==2&&current==Tool.Mosaic,"Separate editable solid privacy masks");
        Do(Tool.Undo);Tests.Verify(layers.Items.Count==count,"Undo automatic batch in one step");
        Do(Tool.Redo);Drag(355,116,355,116);Drag(370,140,373,151);
        Tests.Verify(layers.Items[count].B==new Point(373,151),"Resize one detected mask");
        Message command=new Message();ProcessCmdKey(ref command,Keys.Delete);
        Tests.Verify(layers.Items.Count==count+1,"Remove a false positive without losing nearby masks");
        Drag(443,211,555,239);
        Tests.Verify(layers.Items.Count==count+2&&layers.Items[count+1].Mode==2,"Add a missing mask by hand");
    }
    internal void CheckStickers(){
        ClickTool(Tool.Face);
        Tests.Verify(buttons.FindAll(z=>z.Group==3).Count==80&&BarFits(),"Eight rows on first tab");
        RenderSample("stickers");
        Press(buttons.Find(z=>z.Group==5&&z.Value==1));RenderSample("symbols");
        Tests.Verify(buttons.FindAll(z=>z.Group==3).Count==29,"29 gestures and objects");
        Press(buttons.Find(z=>z.Group==3&&z.Value==108));Drag(462,140,462,140);
        Tests.Verify(!facesExpanded&&layers.Items.Count==1&&layers.Items[0].Mode==108,"Pick and place last sticker");
        Rectangle b=layers.Items[0].Bounds;
        Drag(b.Right,b.Bottom,b.Right+19,b.Bottom+19);
        Tests.Verify(layers.Items[0].IconSize==b.Width+38&&layers.Items.Count==1,"Sticker corner resizing");
        ClickTool(Tool.Face);
        Tests.Verify(buttons.FindAll(z=>z.Group==5).Count==2&&tabs.Length==2&&tabs[0]=="表情"&&tabs[1]=="手势与物品","Only the two HD sticker tabs");
        Press(buttons.Find(z=>z.Group==5&&z.Value==0));
        Press(buttons.Find(z=>z.Group==3&&z.Value==0));Drag(744,116,744,116);
        Tests.Verify(layers.Items.Count==2&&layers.Items[1].Mode==0,"Draw the first smile after changing tabs");
    }
    internal void CheckCompactGrid(){
        ClickTool(Tool.Face);Tests.Verify(BarFits()&&faceMax>0,"Compact grid fits short screens");
        ScrollFaces(8);Tests.Verify(buttons.Exists(z=>z.Group==3&&z.Value==79),"Last sticker reachable by scroll");
    }
}
}
