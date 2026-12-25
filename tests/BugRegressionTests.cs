using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace QingJie {
internal sealed partial class ReviewCanvas {
    internal void CheckEmptyView(){
        int picks=0;
        Pick=delegate{picks++;};
        Size=new Size(160,80);
        Highlight(0,2,true);
        DragText(new Point(12,20),new Point(80,20));
        ZoomBy(2);
        Tests.Verify(Zoom==0&&picks==0&&!Capture,"Empty review ignores navigation and selection");
    }
    internal void CheckZeroSize(){
        int picks=0;
        Pick=delegate{picks++;};
        foreach(Size s in new[]{new Size(0,80),new Size(160,0),Size.Empty}){
            Size=s;
            DragText(new Point(12,20),new Point(80,20));
            using(var m=Placement())Tests.Verify(m.IsInvertible&&picks==0&&!Capture,"No hit testing before layout "+s);
        }
        Size=Picture.Size;
        DragText(new Point(12,20),new Point(80,20));
        Tests.Verify(picks>=2&&Zoom==1,"Selection recovers after restoring the review");
    }
    internal void CheckPick(){
        DragText(new Point(12,20),new Point(80,20));
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,2,20,20,0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,2,20,20,0));
        int picks=0;
        Pick=delegate{picks++;Pick=null;};
        DragText(new Point(12,20),new Point(80,20));
        Tests.Verify(!Capture&&picks==1,"Missing or detached OCR selection handler");
    }
    internal void CheckReviewButtons(){
        int menus=0,length=0;
        MouseUp+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Right)menus++;};
        Pick=delegate(int start,int count){length=count;};
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,12,20,0));
        // WinForms also releases capture in its native button-up handler.
        Native.SendMessage(Handle,0x205,(IntPtr)1,IntPtr.Zero);
        Tests.Verify(selecting&&Capture&&menus==0,"Right release during OCR drag keeps capture and suppresses context menu");
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,90,20,0));
        Tests.Verify(length>0&&!Capture,"OCR selection ends at left release");
        OnMouseDown(new MouseEventArgs(MouseButtons.Middle,1,12,20,0));
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,12,20,0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,70,20,0));
        Tests.Verify(moving&&Capture&&!selecting,"Middle-button review pan survives left click");
        OnMouseUp(new MouseEventArgs(MouseButtons.Middle,1,90,20,0));
        Tests.Verify(!Capture&&!moving,"Review pan ends on its own button");
    }
}
internal partial class Editor {
    internal void CheckTextFonts(){
        TextAt(new Point(25,40),-1);
        Font original=editor.Font;
        StyleEditor();
        Tests.Verify(object.ReferenceEquals(original,editor.Font),"Unchanged text style reuses its font");
        Mode=Mode==1?0:1;StyleEditor();
        Font replacement=editor.Font;
        Tests.Verify(Tests.Released(original)&&!Tests.Released(replacement),"Style change releases only the old font");
        CommitText(true);
        Tests.Verify(Tests.Released(replacement),"Cancelling text releases the last font");
    }
    internal void CheckEditorButtons(){
        if(live){
            Mouse(70,80,0);
            Native.SendMessage(Handle,0x205,(IntPtr)1,IntPtr.Zero);
            Tests.Verify(drag==Dragging.Choose&&Capture&&!chosen,"Right release during region selection keeps capture");
            Mouse(395,300,2);
            Tests.Verify(chosen&&box==Rectangle.FromLTRB(70,80,395,300)&&!Capture,"Selection commits at the final left release");
        }else{
            OnMouseDown(new MouseEventArgs(MouseButtons.Middle,1,240,220,0));
            Mouse(250,230,2);
            Tests.Verify(drag==Dragging.Pan&&Capture,"Left release during editor middle-button pan");
            OnMouseUp(new MouseEventArgs(MouseButtons.Middle,1,270,240,0));
            Tests.Verify(drag==Dragging.None&&!Capture,"Editor pan ends at middle release");
        }
    }
}
internal partial class Tests {
    internal static bool Released(Font font){
        try{font.GetHeight(96);return false;}
        catch(ArgumentException){return true;}
    }
    // Deliver real window messages to hidden test windows only. The machine DPI is unchanged.
    static void SendDpi(Control target,int dpi){
        IntPtr rect=Marshal.AllocHGlobal(16);
        try{
            Marshal.Copy(new[]{40,40,1040,690},0,rect,4);
            Native.SendMessage(target.Handle,0x02E0,(IntPtr)(dpi|(dpi<<16)),rect);
        }finally{Marshal.FreeHGlobal(rect);}
    }
    static void CheckPerMonitor(){
        using(Home home=new Home(""))
        using(Prefs prefs=new Prefs(home))
        using(Readout about=Home.CreateHelp())
        using(Correction correction=new Correction("保留编辑内容"))
        using(Bitmap image=new Bitmap(160,80))
        using(ReviewWindow review=new ReviewWindow(image,new Reading()))
        using(Popup menu=home.TrayMenu()){
            Popup child=menu.Group("更多",Tool.More);
            child.Command("复制",null,"Ctrl+Shift+C");
            ShortcutBox shortcut=(ShortcutBox)prefs.Controls[0];
            LinkLabel link=null;
            foreach(Control control in about.Controls)if(control is LinkLabel)link=(LinkLabel)control;
            shortcut.Choose(Keys.Control|Keys.Shift|Keys.F8);
            IntPtr handle=home.Handle;
            Verify(home.U==Art.WindowScale(home),"Window DPI overrides fallback on handle creation");
            foreach(int dpi in new[]{96,144,192,120,96}){
                foreach(Control target in new Control[]{home,prefs,about,correction,review,menu})SendDpi(target,dpi);
                string at=" at "+dpi+" DPI";
                Verify(home.U==dpi/96f&&home.ClientSize==home.R(0,0,334,166).Size&&home.Controls[0].Bounds==home.R(17,52,218,48)&&
                    home.Font.Size==home.D(14),"Logical launcher bounds and font"+at);
                Control clear=shortcut.Controls[0];
                Verify(shortcut.Bounds==prefs.R(118,20,237,38)&&clear.Right==shortcut.Width-prefs.D(4)&&clear.Height==shortcut.Height-2*prefs.D(4)&&
                    shortcut.Value==(Keys.Control|Keys.Shift|Keys.F8),"Shortcut recording and clear button survive DPI change"+at);
                Verify(link.GetPreferredSize(Size.Empty).Width<=link.Width&&link.Bounds==about.R(16,386,318,25)&&
                    correction.Controls[0].Font.Size==correction.D(16)&&correction.Value=="保留编辑内容","Help and correction dialogs fit"+at);
                Verify(review.Body.Font.Size==review.D(13)&&review.canvas.Top==review.D(40)&&review.canvas.Right<review.Body.Left&&
                    review.Body.Right<=review.Width,"Review panel relayout"+at);
                Verify(menu.Font.Size==home.D(14)&&menu.Items[0].Height==home.D(36)&&menu.Items[3].Height==home.D(9)&&
                    menu.MinimumSize.Width>=home.D(236)&&child.Items[0].Height==home.D(36),"Popup rows, separators and submenu"+at);
                if(dpi==144){Snapshot(prefs,"prefs-144");MenuSnapshot(menu,"tray-144");}
            }
        }
    }
    static void CheckResources(){
        using(Editor editor=new Editor(Demo(),new Rectangle(0,0,1250,800),null))editor.CheckTextFonts();
        Font first,second;
        Popup child;
        using(Popup menu=new Popup()){
            child=menu.Group("更多",Tool.More);
            first=menu.Font;second=child.Font;
        }
        Verify(child.IsDisposed&&Released(first)&&Released(second),"Menu owns nested menus and their custom fonts");
        using(Bitmap b=new Bitmap(100,100))
        using(ReviewWindow view=new ReviewWindow(b,new Reading())){
            first=view.Font;second=view.Body.Font;
        }
        Verify(Released(first)&&Released(second),"Review and text control dispose their fonts");
        using(Home home=new Home("")){
            var tray=new NotifyIcon{Icon=Art.BrandIcon(16)};
            typeof(Home).GetField("tray",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(home,tray);
            home.Dispose();
            using(Bitmap b=Art.BrandIcon(16).ToBitmap())
                Verify(b.Width==16,"Tray teardown without a menu preserves shared icons");
        }
    }
    static void CheckImports(){
        DataObject data=new DataObject();
        data.SetData(DataFormats.FileDrop,false,123);
        Verify(Home.DroppedFile(null)==null&&Home.DroppedFile(data)==null,"Ignore malformed file drop payloads");
        data.SetData(DataFormats.FileDrop,false,new string[0]);
        Verify(Home.DroppedFile(data)==null,"Ignore empty file list");
        data.SetData(DataFormats.FileDrop,false,new[]{"picture.png"});
        Verify(Home.DroppedFile(data)=="picture.png","Accept a normal file list");
        using(Home home=new Home(""))
        using(Prefs prefs=new Prefs(home)){
            var errors=new List<Exception>();
            home.ImportImage(delegate{throw new ExternalException("busy");},errors.Add);
            home.ImportImage(()=>null,errors.Add);
            home.ImportImage(()=>new Bitmap(32001,1),errors.Add);
            Verify(errors.Count==3&&errors[0] is ExternalException&&errors[1].Message.Contains("剪贴板")&&
                errors[2].Message.Contains("图片尺寸"),"Clipboard busy, empty or oversized is handled locally");
            var field=typeof(Home).GetField("preferences",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            field.SetValue(home,prefs);
            bool read=false;
            home.ImportImage(delegate{read=true;return null;},errors.Add);
            using(Bitmap pinCopy=new Bitmap(20,20)){
                home.EditImage(pinCopy);
                bool disposed=false;
                try{int w=pinCopy.Width;}catch(ArgumentException){disposed=true;}
                Verify(!read&&disposed,"Modal preferences block imports and release the pin edit copy");
            }
            field.SetValue(home,null);
        }
    }
    static void CheckBugRegressions(){
        Suite("Per-monitor layout",CheckPerMonitor);
        Suite("Control resources",CheckResources);
        Suite("Image imports",CheckImports);
        Reading text=new Reading();
        text.Boxes.Add(new Rectangle(10,10,120,24));text.Strings.Add("abcdef");
        using(Bitmap picture=new Bitmap(160,80)){
            Func<ReviewCanvas> canvas=()=>new ReviewCanvas{Size=picture.Size,Picture=picture,Document=new TextSelection(text,text.Plain,null)};
            Suite("Empty review",delegate{using(var c=canvas()){c.Picture=null;c.CheckEmptyView();}});
            Suite("Zero-size review",delegate{using(var c=canvas())c.CheckZeroSize();});
            Suite("Detached selection",delegate{using(var c=canvas())c.CheckPick();});
            Suite("Review buttons",delegate{using(var c=canvas())c.CheckReviewButtons();});
        }
        Suite("Editor buttons",delegate{
            foreach(bool live in new[]{true,false})
                using(var editor=new Editor(Demo(),new Rectangle(0,0,1250,800),live?new List<Rectangle>():null))
                    editor.CheckEditorButtons();
        });
        foreach(int dpi in new[]{96,120,144,192}){
            float u=dpi/96f;
            Rectangle screen=new Rectangle(-2480,-370,(int)(1240*u),(int)(770*u));
            Rectangle box=new Rectangle(screen.Left+(int)(10*u),screen.Top+(int)(65*u),(int)(1220*u),(int)(695*u));
            ScrollLayout s=new ScrollLayout(box,screen,u);
            Verify(screen.Contains(s.Track)&&s.Track.Top>s.Bar.Bottom&&s.Track.Height>400*u&&!s.Track.IntersectsWith(s.Hint),
                "Wide selection keeps preview below top toolbar at "+dpi+" DPI");
        }
    }
}
}
