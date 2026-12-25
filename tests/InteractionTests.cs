using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace QingJie {
internal partial class Editor {
    internal void CheckReselection(string cancel){
        Rectangle previous=new Rectangle(360,260,370,190);
        chosen=true;box=previous;LayoutBar();
        Point a=View(new Point(60,70)),b=View(new Point(190,160));
        Mouse(a.X,a.Y,0);Mouse(b.X,b.Y,1);
        Tests.Verify(drag==Dragging.Choose&&!chosen&&tools.IsEmpty,"Start a replacement crop "+cancel);
        if(cancel=="Escape"){
            Message key=new Message();
            ProcessCmdKey(ref key,Keys.Escape);
        }else if(cancel=="deactivate")OnDeactivate(EventArgs.Empty);
        else Capture=false;
        Mouse(b.X+5,b.Y+5,1);
        Tests.Verify(drag==Dragging.None&&chosen&&!Capture&&box==previous&&!tools.IsEmpty&&buttons.Count>0,
            "Cancel preserves crop and toolbar after pointer moves "+cancel);
        using(Bitmap crop=Output())Tests.Verify(crop.Size==previous.Size,"Output keeps the original crop "+cancel);
    }
    internal void CheckFirstSelection(){
        Mouse(90,75,0);Mouse(290,220,1);Capture=false;
        Mouse(120,125,1);
        Tests.Verify(!chosen&&drag==Dragging.None&&tools.IsEmpty&&box==windows[0],"Cancel first capture returns to window hover");
    }
}
internal sealed partial class Home {
    [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr owner);
    internal void CheckCountdown(){
        HideWindow=false;Delay=10;
        Message message=Message.Create(Handle,0x100,(IntPtr)Keys.F1,IntPtr.Zero);
        Snap(Delay,true);
        Tests.Verify(busy&&wait.Enabled&&quickTranslate,"Start delayed translation with the launcher left open");
        // Never let a failing shortcut guard run an actual capture or strand a modal test window.
        wait.Stop();
        bool opened=false;
        using(var dismiss=new Timer{Interval=50}){
            dismiss.Tick+=delegate{
                IntPtr popup=GetLastActivePopup(Handle);
                if(popup==IntPtr.Zero||popup==Handle)return;
                opened=true;Native.PostMessage(popup,0x10,IntPtr.Zero,IntPtr.Zero);
            };
            dismiss.Start();
            bool help=ProcessCmdKey(ref message,Keys.F1);
            bool file=ProcessCmdKey(ref message,Keys.Control|Keys.O);
            Tests.Verify(help&&file&&!opened&&busy&&quickTranslate,"F1 and Ctrl+O cannot open modal dialogs during countdown");
        }
        bool captured=false;
        wait.Start();Enabled=false;
        FinishCountdown(delegate{captured=true;});
        Enabled=true;
        Tests.Verify(!captured&&!busy&&!quickTranslate&&!wait.Enabled&&CanEdit,"Disabled owner cancels countdown without capturing");
        using(var modal=new Form{Opacity=0,ShowInTaskbar=false}){
            modal.Shown+=delegate{
                Snap(Delay);
                Tests.Verify(!busy&&!wait.Enabled,"A modal owner rejects a capture request from the tray");
                modal.Close();
            };
            modal.ShowDialog(this);
        }
        Snap(Delay);
        int takes=0;
        FinishCountdown(delegate{takes++;});
        FinishCountdown(delegate{takes++;});
        Tests.Verify(takes==1&&!wait.Enabled,"After modal closes the next delayed capture runs once");
    }
    internal void CheckDelaySave(){
        ChangeDelay(2);
        string text=delay.Text,caption=capture.Text,original=File.ReadAllText(cfg);
        bool blocked=false;
        using(var locked=File.Open(cfg,FileMode.Open,FileAccess.Read,FileShare.Read)){
            try{ChangeDelay(0);}
            catch(IOException){blocked=true;}
            catch(UnauthorizedAccessException){blocked=true;}
        }
        Tests.Verify(blocked&&Delay==2&&delay.Text==text&&capture.Text==caption,"Failed delay save preserves the current delay and captions");
        Tests.Verify(File.ReadAllText(cfg)==original&&Directory.GetFiles(Path.GetDirectoryName(cfg)).Length==1,
            "Failed delay save preserves the file without leaving a temporary copy");
        ChangeDelay(5);
        using(Home next=new Home(cfg))Tests.Verify(Delay==5&&next.Delay==5&&delay.Text!=text,"Retry delay save updates memory, UI and disk");
    }
}
internal partial class Tests {
    static void CheckTinyMark(){
        using(Bitmap image=new Bitmap(64,40)){
            var mark=new Mark{Kind=Tool.Translate,Color=Color.Black,Background=Color.White,Number=14,
                Content="译文",Width=1,A=new Point(1,2),B=new Point(2,32)};
            using(Graphics g=Graphics.FromImage(image)){
                g.Clear(Color.Magenta);
                mark.Draw(g,image);
                using(var matrix=g.Transform)Verify(matrix.IsIdentity&&mark.TranslatedText.IsEmpty,"One-pixel mark leaves no invalid transform or text bounds");
            }
            Verify(image.GetPixel(1,10).ToArgb()==Color.Magenta.ToArgb(),"No erasure under unrenderable translation");
        }
    }
    static void CheckLineSpacing(int gap){
        using(Bitmap image=new Bitmap(220,70)){
            using(Graphics g=Graphics.FromImage(image))g.Clear(Color.White);
            image.SetPixel(0,12,Color.Magenta);
            Reading text=new Reading();
            text.Strings.AddRange(new[]{"a","b","Save","ID"});
            text.Boxes.AddRange(new[]{new Rectangle(0,5,1,14),new Rectangle(1+gap,5,30,14),
                new Rectangle(8,36,48,18),new Rectangle(56+gap,36,48,18)});
            var result=new Translation{Lines=new[]{"甲","b","保存","ID"}};
            Point offset=new Point(83,52);
            var marks=Editor.PaintTranslation(image,text,result,offset);
            Verify(marks.Count==1&&marks[0].Mode==2&&marks[0].TranslatedText.Width>0&&marks[0].B.X<=offset.X+56+gap,
                "Translate the normal adjacent row without painting its neighbour, gap "+gap);
            Verify(image.GetPixel(0,12).ToArgb()==Color.Magenta.ToArgb(),"Retain original narrow OCR pixels, gap "+gap);
            result.Lines[1]="乙";
            marks=Editor.PaintTranslation(image,text,result,offset);
            Verify(marks.Count==2&&marks[0].Mode==1&&marks[0].A.X>offset.X&&image.GetPixel(0,12).ToArgb()==Color.Magenta.ToArgb(),
                "An adjacent translated row also preserves its narrow neighbour, gap "+gap);
        }
    }
    static void CheckBareSettings(){
        string name="test-"+Guid.NewGuid().ToString("N")+".ini";
        try{
            using(Home app=new Home(name))Verify(app.SetShortcut(Keys.None,false),"Save settings using only a file name");
            using(Home next=new Home(name))Verify(next.Shortcut==Keys.None&&!next.HideWindow,"Reload settings using only a file name");
        }finally{if(File.Exists(name))File.Delete(name);}
    }
    static void CheckDelayPersistence(){
        string folder=Path.GetFullPath(Path.Combine("build","delay-"+Guid.NewGuid().ToString("N")));
        string path=Path.Combine(folder,"settings.ini");
        try{
            using(var app=new Home(path))app.CheckDelaySave();
        }finally{
            if(File.Exists(path))File.Delete(path);
            if(Directory.Exists(folder))Directory.Delete(folder);
        }
    }
    static void CheckEarlyActivation(){
        using(var signal=new System.Threading.AutoResetEvent(false))
        using(var app=new Form{Opacity=0,ShowInTaskbar=false})
        using(var timeout=new Timer{Interval=4000}){
            int received=0;
            bool ready=false,onUi=true;
            app.Shown+=delegate{app.Hide();ready=true;};
            timeout.Tick+=delegate{app.Close();};timeout.Start();
            Verify(!app.IsHandleCreated,"Second instance signals before a window handle exists");
            signal.Set();
            Program.RunWithActivation(app,signal,delegate{
                onUi&=ready&&app.IsHandleCreated&&!app.InvokeRequired;
                if(++received==1)signal.Set();
                else app.Close();
            });
            Verify(received==2&&onUi,"Process both early and later wake-ups on the UI thread after tray startup");
        }
    }
    static void CheckInteractions(){
        Suite("Minimum translation width",CheckTinyMark);
        foreach(int gap in new[]{0,1})Suite("Narrow OCR interval "+gap,delegate{CheckLineSpacing(gap);});
        Suite("Reselect image",delegate{
            Rectangle area=new Rectangle(0,0,1250,800);
            foreach(string cancel in new[]{"Escape","capture loss","deactivate"})
                using(var editor=new Editor(Demo(),area,null))editor.CheckReselection(cancel);
            using(var editor=new Editor(Demo(),area,new List<Rectangle>{new Rectangle(60,54,520,310)})){
                editor.CheckFirstSelection();editor.CheckReselection("Escape");
            }
        });
        Suite("Bare settings file",CheckBareSettings);
        Suite("Delayed capture",delegate{using(var app=new Home(""))app.CheckCountdown();});
        Suite("Delay persistence",CheckDelayPersistence);
        Suite("Startup activation",CheckEarlyActivation);
    }
}
}
