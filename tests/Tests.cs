using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;

namespace QingJie {
internal partial class Editor {
    internal void Mouse(int x,int y,int step) {
        MouseEventArgs e=new MouseEventArgs(MouseButtons.Left,1,x,y,0);
        if(step==0)OnMouseDown(e);else if(step==1)OnMouseMove(e);else OnMouseUp(e);
    }
    internal void Drag(int x,int y,int tx,int ty){
        Mouse(x,y,0);Mouse(tx,ty,1);Mouse(tx,ty,2);
    }
    internal void SetMode(int value){Mode=value;if(facesExpanded)FoldFaces();}
    internal void FinishText(string s){editor.Text=s;CommitText();}
    internal void RenderSample(string file) {
        using(Bitmap b=new Bitmap(Width,Height)){
            using(Graphics g=Graphics.FromImage(b))OnPaint(new PaintEventArgs(g,new Rectangle(Point.Empty,b.Size)));
            b.Save("build\\"+file+".png",ImageFormat.Png);
        }
    }
    internal void ClickTool(Tool t){
        ButtonZone zone=buttons.Find(b=>b.Group==0&&b.Tool==t);
        if(zone==null)throw new Exception("Missing toolbar item "+t);
        int x=zone.Rect.X+zone.Rect.Width/2,y=zone.Rect.Y+zone.Rect.Height/2;
        Mouse(x,y,0);Mouse(x,y,2);
    }
    internal bool BarFits(){return ClientRectangle.Contains(tools)&&(palette.IsEmpty||ClientRectangle.Contains(palette));}
}
internal partial class Tests {
    static int passed,failed;
    internal static void Verify(bool ok,string title){
        if(ok)passed++;else failed++;
        Console.WriteLine((ok?"[OK] ":"[FAIL] ")+title);
    }
    static void Suite(string title,Action run){try{run();}catch(Exception error){Console.WriteLine("ERROR "+title+"  "+error);failed++;}}
    static void Snapshot(Form f,string name){
        IntPtr parent=f.Handle;
        foreach(Control c in f.Controls){
            IntPtr child=c.Handle;
            foreach(Control nested in c.Controls){IntPtr handle=nested.Handle;}
        }
        using(Bitmap b=new Bitmap(f.Width,f.Height)){
            f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save("build\\"+name+".png",ImageFormat.Png);
        }
    }
    static Bitmap Demo(){
        Bitmap b=new Bitmap(1250,800,PixelFormat.Format32bppRgb);
        using(Graphics g=Graphics.FromImage(b)){
            g.Clear(Color.FromArgb(229,238,240));Art.Quality(g);
            Art.Fill(g,new Rectangle(120,70,1010,595),18,Color.White);
            Art.Label(g,"项目周报",new Rectangle(190,125,400,58),36,Art.Ink,true,StringAlignment.Near);
            Art.Label(g,"查看本周项目进度，更新迭代安排。",new Rectangle(190,199,600,40),22,Art.Muted,false,StringAlignment.Near);
            Art.Fill(g,new Rectangle(190,265,860,115),12,Art.Surface);
            Art.Label(g,"本周完成",new Rectangle(228,278,250,35),18,Art.Muted,false,StringAlignment.Near);
            Art.Label(g,"84%",new Rectangle(228,311,201,58),34,Art.Accent,true,StringAlignment.Near);
            Art.Fill(g,new Rectangle(385,310,608,16),8,Art.Border);
            Art.Fill(g,new Rectangle(385,310,512,16),8,Art.Accent);
            Art.Label(g,"评审材料",new Rectangle(220,409,300,50),22,Art.Ink,true,StringAlignment.Near);
            Art.Label(g,"待确认  ·  请在周五前核对",new Rectangle(220,463,570,42),21,Art.Muted,false,StringAlignment.Near);
            Art.Label(g,"联系电话 13812345678",new Rectangle(220,524,570,40),22,Art.Muted,false,StringAlignment.Near);
        }
        return b;
    }
    static void CheckAbout(){
        const string url="https://github.com/MinamiYamada-afk/QingJie";
        using(Readout about=Home.CreateHelp()){
            System.Diagnostics.ProcessStartInfo request=null;
            string copied=null;
            about.OpenBrowser=info=>request=info;
            about.CopyText=value=>copied=value;
            LinkLabel link=null;ActionButton copy=null;TextBox text=null;
            foreach(Control c in about.Controls){
                if(c is LinkLabel)link=(LinkLabel)c;
                if(c is ActionButton && c.Text=="复制链接")copy=(ActionButton)c;
                if(c is TextBox)text=(TextBox)c;
            }
            Snapshot(about,"about");
            Verify(about.Text.Contains("关于轻截")&&text.ReadOnly&&text.Text.Contains(typeof(Home).Assembly.GetName().Version.ToString(3)),"About shows current version and read-only help");
            Verify(link!=null&&link.Text==url&&link.TabStop&&copy!=null,"Repository URL and copy button");
            Verify(link.GetPreferredSize(Size.Empty).Width<=link.Width&&link.Bottom<=about.ClientSize.Height&&link.Right<=copy.Left&&copy.Right<=((Control)about.CancelButton).Left,"Repository link fits without overlapping actions");
            about.Opacity=0;about.Show();
            Verify(request==null&&copied==null,"Showing help never launches a browser or modifies the clipboard");
            ((IButtonControl)link).PerformClick();
            Verify(request!=null&&request.UseShellExecute&&request.FileName==url&&request.Arguments==""&&copied==null&&about.Visible,"Link opens only the fixed HTTPS address without copying");
            request=null;
            copy.PerformClick();
            Verify(copied==url&&request==null&&about.Visible,"Copy sends just the repository URL without opening a browser");
            about.CancelButton.PerformClick();
            Verify(!about.Visible,"About closes normally");
        }
        using(Readout qr=new Readout("二维码内容",url)){
            bool hasLink=false;foreach(Control c in qr.Controls)if(c is LinkLabel)hasLink=true;
            Verify(!hasLink&&!((TextBox)qr.Controls[0]).ReadOnly,"QR content stays editable and has no automatic link");
        }
    }
    static void CheckAppIcon(){
        foreach(int size in new[]{16,20,24,28,32,36,40,48,56,60,64,72,80,96,128}){
            Icon icon=Art.BrandIcon(size);
            using(Bitmap bitmap=icon.ToBitmap()){
                int white=0,teal=0;
                for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                    Color p=bitmap.GetPixel(x,y);
                    if(p.A>200&&p.R>210&&p.G>210&&p.B>210)white++;
                    if(p.A>200&&p.G-p.R>45&&p.B-p.R>45)teal++;
                }
                Verify(icon.Width==size&&icon.Height==size&&bitmap.GetPixel(0,0).A<20&&
                    white>size*size/10&&teal>size*size/3,"App icon transparency and foreground at "+size+" px");
            }
        }
    }
    static void CheckUi(){
        using(Home home=new Home(Path.GetFullPath("build\\ui-sample.ini"))){
            home.SetShortcut(home.Shortcut);
            typeof(Home).GetMethod("RefreshControls",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(home,null);
            Snapshot(home,"home");
            using(Prefs p=new Prefs(home)){
                Snapshot(p,"prefs");
                ShortcutBox box=(ShortcutBox)p.Controls[0];
                box.Record(Keys.Control|Keys.Shift|Keys.D8);
                Snapshot(p,"shortcut");
                box.Record(Keys.X);
                Snapshot(p,"shortcut-warning");
            }
            home.SetShortcut(Keys.None);
        }
        using(Pinned pin=new Pinned(Demo(),new Point(100,100)))Snapshot(pin,"pin");
        using(Readout r=new Readout("二维码内容","这是一段识别结果。"))Snapshot(r,"readout");
        Verify(true,"Forms can be built and rendered");
    }
    static void CheckEditor(){
        Rectangle desk=new Rectangle(0,0,1250,800);
        using(Editor e=new Editor(Demo(),desk,new List<Rectangle>{new Rectangle(120,70,1010,595)})){
            e.Mouse(500,300,1);
            Rectangle check=e.box;
            Verify(!e.chosen&&check.Width==1010,"Hover snaps to synthetic window");
            e.RenderSample("pick");
            e.Drag(145,105,1080,592);
            Verify(e.chosen&&e.box==new Rectangle(145,105,935,487),"Drag selection");
            e.Drag(1080,592,1100,608);
            check=e.box;Verify(check.Right==1100&&check.Bottom==608,"Resize via lower-right handle");
            e.ClickTool(Tool.Box);
            e.Drag(207,275,349,369);
            e.ClickTool(Tool.Arrow);e.Drag(520,413,359,344);
            e.ClickTool(Tool.Pen);e.Drag(213,501,497,505);
            e.ClickTool(Tool.Face);e.SetMode(7);e.Drag(822,210,822,210);
            e.ClickTool(Tool.Mosaic);e.SetMode(1);e.Drag(310,522,505,567);
            Verify(e.layers.Items.Count==5,"Rectangle, arrow, brush, sticker and mosaic");
            e.RenderSample("toolbar");
            e.ClickTool(Tool.Text);e.Mouse(640,422,0);e.FinishText("本周进度");
            e.Do(Tool.Step);e.Drag(180,437,180,437);
            Verify(e.layers.Items.Count==7,"Text and step marker");
            e.ClickTool(Tool.Undo);Verify(e.layers.Items.Count==6&&e.layers.CanRedo,"Undo");
            e.Do(Tool.Redo);Verify(e.layers.Items.Count==7,"Redo");
            e.Do(Tool.Move);e.Drag(660,441,670,461);
            Verify(e.layers.Items[5].A==new Point(650,442),"Select and move text");
            e.ClickTool(Tool.Arrow);
            e.RenderSample("annotated");
            using(Bitmap crop=e.Output()){
                Verify(crop.Width==955&&crop.Height==503,"Export is original resolution, cropped");
                Verify(crop.GetPixel(0,0).ToArgb()==Color.White.ToArgb(),"No selection chrome in output");
                crop.Save("build\\cropped.png",ImageFormat.Png);
            }
            foreach(Tool t in new Tool[]{Tool.Box,Tool.Oval,Tool.Arrow,Tool.Mosaic,Tool.Highlight,Tool.Face,Tool.Text,Tool.Pen,Tool.Step}) {
                e.Do(t);Verify(e.BarFits(),"Palette fits "+t);
            }
        }
        using(Editor e=new Editor(Demo(),desk,new List<Rectangle>())){
            e.Drag(140,185,140,185);Verify(e.box==desk&&e.chosen,"Click selects monitor");
            e.ClickTool(Tool.Face);Verify(e.BarFits(),"Full screen palette");
            e.RenderSample("full");
        }
        using(Editor e=new Editor(Demo(),new Rectangle(0,0,1000,690),null)){
            e.Do(Tool.Oval);e.RenderSample("imageedit");
            using(Bitmap img=e.Output())Verify(img.Size==new Size(1250,800),"Image editor retains full output resolution");
        }
    }
    static void CheckRead(){
        using(Bitmap b=new Bitmap(960,330,PixelFormat.Format32bppRgb)){
            using(Graphics g=Graphics.FromImage(b)){
                g.Clear(Color.FromArgb(245,245,245));Art.Quality(g);
                g.FillRectangle(Brushes.SteelBlue,25,29,64,64);g.FillEllipse(Brushes.Orange,38,33,30,36);
                g.FillRectangle(Brushes.LightPink,42,76,42,13);
                Art.Label(g,"小明",new Rectangle(105,32,200,25),19,Art.Muted,false,StringAlignment.Near);
                Art.Label(g,"截图测试 12345678",new Rectangle(100,70,680,92),42,Color.Black,true,StringAlignment.Near);
                Art.Label(g,"轻截文字识别 2026",new Rectangle(100,182,680,92),42,Color.Black,true,StringAlignment.Near);
            }
            Reading r=Recognition.Read(b);Console.WriteLine(r.Plain);
            Console.WriteLine("OCR Boxes {0}",string.Join(" ",r.Boxes));
            Verify(r.Plain.Replace(" ","").Contains("12345678")&&r.Plain.Contains("测试"),"Windows OCR Chinese and numbers");
            bool used;
            List<Rectangle> masks=Recognition.Masks(b,out used);
            Console.WriteLine("Masks {0}",string.Join(" ",masks));
            Verify(used&&masks.Count>=2,"Privacy detection");
            Verify(masks.Exists(v=>v.Contains(54,53)),"Avatar found");
            Verify(masks.Exists(v=>v.Contains(new Rectangle(110,34,36,19))),"Nickname lower edge fully covered");
            Verify(!masks.Exists(v=>v.IntersectsWith(new Rectangle(105,197,368,47))),"Large ordinary characters are not avatars");
            Verify(masks.Exists(v=>v.Contains(396,118)),"Number found");
            using(Graphics g=Graphics.FromImage(b))new Mark{Kind=Tool.AutoMask,Boxes=masks}.Draw(g,b);
            b.Save("build\\masked.png",ImageFormat.Png);
        }
        Verify(Recognition.SelfTest(),"Embedded QR reader");
    }
    static Bitmap Page(){
        Bitmap b=new Bitmap(650,1930,PixelFormat.Format32bppRgb);
        using(Graphics g=Graphics.FromImage(b)){
            g.Clear(Color.White);Art.Quality(g);Random random=new Random(8711);
            for(int y=0;y<1900;y+=53){
                using(Brush br=new SolidBrush(Color.FromArgb(random.Next(20,205),random.Next(72,216),random.Next(70,230))))g.FillRectangle(br,15,y+12,36,29);
                Art.Label(g,"条目 "+y+"    截图与标注    "+random.Next(1100,99999),new Rectangle(80,y,400,45),18,Art.Ink,false,StringAlignment.Near);
                g.FillRectangle(Brushes.Silver,420,y+10,random.Next(20,180),15);
            }
        }return b;
    }
    static Bitmap Viewport(Bitmap page,int y,bool header){
        Bitmap img=Images.Copy(page,new Rectangle(0,y,page.Width,510));
        if(header)using(Graphics g=Graphics.FromImage(img)) {
            g.FillRectangle(Brushes.LightGray,0,0,page.Width,62);g.FillRectangle(Brushes.Azure,0,474,page.Width,36);
            Art.Label(g,"固定标题",new Rectangle(5,0,200,60),18,Color.Black);
        }
        return img;
    }
    static void CheckScroll(){
        using(Bitmap page=Page()) foreach(bool header in new[]{false,true})using(Bitmap first=Viewport(page,335,header))using(Stitcher s=new Stitcher(first)) {
            int old=335;
            foreach(int y in new[]{335,517,741,844,635,481,245,98,0})using(Bitmap v=Viewport(page,y,header)){
                int delta=s.Add(v);Verify(delta==y-old,"Scroll "+(header?"fixed bar ":"")+(y-old)+" measured "+delta);old=y;
            }
            Verify(s.Image.Height==1354,"Scrolling back avoids duplicates");
            int errors=0;
            for(int y=65;y<1290;y+=3)for(int x=24;x<650;x+=12)if(s.Image.GetPixel(x,y).ToArgb()!=page.GetPixel(x,y).ToArgb())errors++;
            Verify(errors==0,"Seam pixel samples match page ("+errors+" different)");
            using(Bitmap white=new Bitmap(650,510)){Verify(s.Add(white)==int.MinValue,"Unrelated frame is rejected");}
            using(Bitmap preview=Images.Resize(s.Image,325,677))preview.Save(header?"build\\result-fixed.png":"build\\result.png",ImageFormat.Png);
        }
    }
    static void CheckKeyDialog() {
        string cfg=Path.GetFullPath("build\\dialog-"+Guid.NewGuid().ToString("N")+".ini");
        using(Home app=new Home(cfg))using(Prefs p=new Prefs(app)){
            // Exercise the real dialog and command processing without sending desktop keystrokes.
            p.Opacity=0;p.ShowInTaskbar=false;
            Exception error=null;
            p.Shown+=delegate {
                p.BeginInvoke(new Action(delegate{
                    try {
                        ShortcutBox box=(ShortcutBox)p.ActiveControl;
                        Verify(box.Focused,"Dialog starts ready to record");
                        box.Record(Keys.Control|Keys.Shift|Keys.D8);
                        Snapshot(p,"shortcut-focused");
                        ((Button)box.Controls[0]).PerformClick();
                        Verify(box.Value==Keys.None&&box.Focused,"Clear button resets the field and keeps focus");
                        foreach(Control c in p.Controls)if(c.Text=="恢复默认")((Button)c).PerformClick();
                        Verify(box.Value==Hotkeys.Default,"Restore default shortcut");
                        box.Record(Keys.F8);p.RegisteredKey(Hotkeys.Default);
                        Verify(box.Value==Hotkeys.Default,"Current registered key is routed to the recorder");
                        Message alt=Message.Create(box.Handle,0x104,(IntPtr)(Keys.Alt|Keys.F19),IntPtr.Zero);
                        Verify(box.PreProcessMessage(ref alt)&&box.Value==(Keys.Alt|Keys.F19),"System key reaches the recorder");
                        Message enter=Message.Create(box.Handle,0x100,(IntPtr)Keys.Enter,IntPtr.Zero);
                        box.PreProcessMessage(ref enter);
                    }catch(Exception ex){error=ex;}
                    finally{if(p.DialogResult==DialogResult.None)p.Close();}
                }));
            };
            DialogResult result=p.ShowDialog();
            if(error!=null)throw error;
            Verify(result==DialogResult.OK&&app.Shortcut==(Keys.Alt|Keys.F19)&&File.Exists(cfg),"Enter applies the recorded key");
            app.SetShortcut(Keys.None);
        }
        File.Delete(cfg);
    }
    static void CheckKeys(){
        Verify(Hotkeys.Problem(Keys.Alt|Keys.A)!=null&&Hotkeys.Problem(Keys.Control|Keys.Alt|Keys.A)!=null,"Protect existing screenshot shortcuts");
        Verify(Hotkeys.Problem(Keys.Alt|Keys.F4)!=null&&Hotkeys.Problem(Keys.Control|Keys.Alt|Keys.Delete)!=null,"Reserved keys rejected");
        Verify(Hotkeys.Problem(Keys.Shift|Keys.ShiftKey)!=null&&Hotkeys.Problem(Keys.LWin)!=null,"A modifier by itself cannot register");
        Verify(Hotkeys.Problem(Keys.Control|Keys.OemQuestion)==null&&Hotkeys.Format(Keys.Control|Keys.OemQuestion)=="Ctrl + /","Punctuation labels");
        Verify(Hotkeys.Format(Keys.Alt|Keys.NumPad0)=="Alt + Num0"&&Hotkeys.Format(Keys.Control|Keys.D0)=="Ctrl + 0","Numeric row and keypad are distinct");
        Verify(Hotkeys.Problem(Keys.F8)==null&&Hotkeys.Problem(Keys.Control|Keys.Alt|Keys.Shift|Keys.P)==null,"Single function key and three modifiers");
        string cfg=Path.GetFullPath("build\\keys-"+Guid.NewGuid().ToString("N")+".ini");
        using(Home app=new Home(cfg)){
            using(Prefs p=new Prefs(app)){
                ShortcutBox box=(ShortcutBox)p.Controls[0];
                Verify(box.Value==Hotkeys.Default&&p.ActiveControl==box,"Recorder opens with existing shortcut");
                box.Record(Keys.Control|Keys.ControlKey);
                box.Record(Keys.Control|Keys.Alt|Keys.Menu);
                Verify(box.Value==Hotkeys.Default&&box.Text=="Ctrl + Alt + …","Preview held modifiers without committing them");
                box.Release(Keys.Control|Keys.Menu);box.Release(Keys.ControlKey);
                Verify(box.Text=="Ctrl + Alt + X","Modifier release restores previous value");
                box.Record(Keys.Control|Keys.Shift|Keys.D8);
                box.Release(Keys.Control|Keys.ShiftKey);box.Release(Keys.ControlKey);
                Verify(box.Text=="Ctrl + Shift + 8"&&box.Error==null,"Recording survives modifier release");
                box.Record(Keys.A);Verify(box.Error!=null&&box.Text=="Ctrl + Shift + 8","Plain typing keeps the last accepted key");
                box.Record(Keys.Alt|Keys.A);Verify(box.Error!=null&&box.Value==(Keys.Control|Keys.Shift|Keys.D8),"Reserved combinations keep the draft");
                box.Record(Keys.LWin);box.Record(Keys.X);box.Release(Keys.LWin);
                Verify(box.Error!=null&&box.Value==(Keys.Control|Keys.Shift|Keys.D8),"System modifier cannot be dropped from a key");
                Verify(!box.Record(Keys.Enter)&&!box.Record(Keys.Escape)&&!box.Record(Keys.Tab)&&!box.Record(Keys.Alt|Keys.F4),"Pass dialog navigation to the form");
                box.Record(Keys.Back);Verify(box.Value==Keys.None&&box.Error==null,"Backspace disables the shortcut");
                box.Release(Keys.PrintScreen);Verify(box.Text=="PrtSc","Print Screen on key-up");
                box.Record(Keys.Delete);Verify(box.Value==Keys.None,"Delete clears");
                Message m=Message.Create(box.Handle,0x100,(IntPtr)Keys.F9,IntPtr.Zero);
                Verify(box.PreProcessMessage(ref m)&&box.Value==Keys.F9,"Real WinForms command path accepts a function key");
            }
            Verify(app.Shortcut==Hotkeys.Default&&!File.Exists(cfg),"Dismissed changes leave settings intact");
            Keys key1=Keys.Control|Keys.Alt|Keys.F21, key2=Keys.Control|Keys.Shift|Keys.F22;
            using(Form competing=new Form()){
                Verify(app.SetShortcut(key1,false),"Save a new key and window preference");
                Verify(Native.RegisterHotKey(competing.Handle,840,0x4006,(uint)Keys.F22),"Simulate another owner");
                Verify(!app.SetShortcut(key2,true)&&app.Shortcut==key1&&!app.HideWindow,"Failed registration preserves live settings");
                Verify(!Native.RegisterHotKey(competing.Handle,841,0x4003,(uint)Keys.F21),"Old key still registered after conflict");
                using(Home next=new Home(cfg))Verify(next.Shortcut==key1&&!next.HideWindow,"Conflict leaves the saved file intact");
                Native.UnregisterHotKey(competing.Handle,840);
                Verify(app.SetShortcut(key2,true)&&app.SetShortcut(key2,false),"Change key or keep it and toggle a preference");
                Verify(Native.RegisterHotKey(competing.Handle,842,0x4003,(uint)Keys.F21),"Replaced key is immediately released");
                Native.UnregisterHotKey(competing.Handle,842);
                using(Home next=new Home(cfg))Verify(next.Shortcut==key2&&!next.HideWindow,"Custom shortcut reloads after restart");
                Verify(app.SetShortcut(Keys.None,true)&&Native.RegisterHotKey(competing.Handle,843,0x4006,(uint)Keys.F22),"Disabling releases the key");
                Native.UnregisterHotKey(competing.Handle,843);
                using(Home next=new Home(cfg))Verify(next.Shortcut==Keys.None&&next.HideWindow,"Disabled shortcut reloads after restart");
            }
        }
        File.Delete(cfg);
        using(Form f=new Form()){
            bool key=Native.RegisterHotKey(f.Handle,830,0x4003,(uint)Keys.X);
            Console.WriteLine("Ctrl+Alt+X available in test session: "+key);
            if(key)Verify(Native.UnregisterHotKey(f.Handle,830),"Temporary key released");
        }
    }
    static void CheckOutput(){
        using(Bitmap img=Demo())
        using(Bitmap flat=img.Clone(new Rectangle(Point.Empty,img.Size),PixelFormat.Format24bppRgb))
        using(MemoryStream png=new MemoryStream()){
            img.Save(png,ImageFormat.Png);
            DataObject data=Images.ImageData(flat,png);
            Verify(data.GetDataPresent("PNG")&&data.ContainsImage(),"Clipboard carries Bitmap and PNG (memory test)");
            using(Bitmap decoded=new Bitmap((Stream)data.GetData("PNG"))){
                Verify(decoded.Size==img.Size&&img.GetPixel(410,320)==decoded.GetPixel(410,320),"PNG pixels and dimensions retained");
            }
            foreach(ImageFormat type in new[]{ImageFormat.Jpeg,ImageFormat.Bmp,ImageFormat.Png})
            using(MemoryStream buffer=new MemoryStream()){
                img.Save(buffer,type);buffer.Position=0;
                using(Bitmap decoded=new Bitmap(buffer))Verify(img.Size==decoded.Size,"Export "+type);
            }
        }
        using(Editor ed=new Editor(Demo(),new Rectangle(0,0,1250,800),new List<Rectangle>())){
            ed.Drag(1020,540,150,115);Verify(ed.box==new Rectangle(150,115,870,425),"Reverse rectangular selection");
            ed.ClickTool(Tool.Mosaic);ed.SetMode(2);ed.Drag(245,154,372,215);
            using(Bitmap b=ed.Output())Verify(b.GetPixel(123,63).ToArgb()==Color.Black.ToArgb(),"Opaque privacy block");
            ed.Do(Tool.Highlight);ed.Drag(233,200,531,202);
            using(Bitmap b=ed.Output())Verify(b.GetPixel(298,87).B<239,"Highlighter alpha blend");
            ed.ClickTool(Tool.Oval);ed.SetMode(1);ed.Drag(611,211,687,290);
            using(Bitmap b=ed.Output())Verify(b.GetPixel(495,140).G<90,"Filled ellipse retains pen color");
            ed.ClickTool(Tool.Mosaic);ed.SetMode(0);ed.Drag(245,423,378,437);
            Verify(ed.layers.Items.Count==4,"Mosaic brush and undo stack");
            ed.ClickTool(Tool.Undo);ed.ClickTool(Tool.Pen);ed.Drag(150,280,215,390);
            ed.Drag(251,350,307,416);
            Verify(!ed.layers.CanRedo,"Redo branch reset after new annotation");
        }
        using(Bitmap original=Page())
        using(Bitmap first=Viewport(original,200,false))
        using(Stitcher track=new Stitcher(first)){
            foreach(int y in new[]{312,396,547,704,855,918,1040,1122,1280,1380})
                using(Bitmap v=Viewport(original,y,false))track.Add(v);
            Verify(track.Image.Height==1690,"Continuous scrolling across ten captures");
        }
    }
    [STAThread] static int Main(string[] args) {
        Program.Resolve();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==1&&args[0]=="--translate")return TranslateTest();
        if(args.Length==1&&args[0]=="--ocr-benchmark")return MeasureOcr();
        CheckBugRegressions();
        CheckInteractions();
        Suite("Shortcut dialog",CheckKeyDialog);
        Suite("Long capture",CheckLongCapture);
        Suite("Fast scroll and recovery",CheckRapidScroll);
        Suite("New features",CheckFeatures);
        Suite("OCR and translation planning",CheckOcrAndDirections);
        Suite("OCR seams",CheckOcrSeams);
        Suite("Protected values and edits",CheckProtectedText);
        Suite("About",CheckAbout);
        Suite("Icon",CheckAppIcon);
        Suite("Forms",CheckUi);Suite("Editor",CheckEditor);Suite("Scroll",CheckScroll);Suite("Recognition",CheckRead);Suite("Keys",CheckKeys);Suite("Output",CheckOutput);
        Console.WriteLine("PASS "+passed+" FAIL "+failed);return failed;
    }
}
}
