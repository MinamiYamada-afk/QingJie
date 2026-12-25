using System;
using System.Drawing;
using System.Windows.Forms;

namespace QingJie {
internal static class Hotkeys {
    internal const Keys Default=Keys.Control|Keys.Alt|Keys.X;
    internal const Keys Modifiers=Keys.Control|Keys.Alt|Keys.Shift;

    internal static Keys Modifier(Keys code) {
        switch(code) {
            case Keys.ControlKey:case Keys.LControlKey:case Keys.RControlKey:return Keys.Control;
            case Keys.Menu:case Keys.LMenu:case Keys.RMenu:return Keys.Alt;
            case Keys.ShiftKey:case Keys.LShiftKey:case Keys.RShiftKey:return Keys.Shift;
            default:return Keys.None;
        }
    }
    internal static string Problem(Keys key) {
        if(key==Keys.None)return null;
        Keys code=key&Keys.KeyCode, mods=key&Keys.Modifiers;
        if(key==(Keys.Alt|Keys.A)||key==(Keys.Control|Keys.Alt|Keys.A))
            return "为避免和其他截图工具冲突，请换一组。";
        if((mods&~Modifiers)!=0||code==Keys.LWin||code==Keys.RWin||
            code==Keys.Escape||code==Keys.Tab||key==(Keys.Alt|Keys.F4)||
            key==(Keys.Control|Keys.Alt|Keys.Delete))
            return "这是系统或窗口操作键，请换一组。";
        if((code>=Keys.F1&&code<=Keys.F24)||code==Keys.PrintScreen||code==Keys.Pause||code==Keys.Scroll)
            return null;
        if(mods==Keys.None)return "普通按键请搭配 Ctrl、Alt 或 Shift 使用。";
        if((code>=Keys.A&&code<=Keys.Z)||(code>=Keys.D0&&code<=Keys.D9)||
           (code>=Keys.NumPad0&&code<=Keys.Divide)||(code>=Keys.PageUp&&code<=Keys.Down)||
           (code>=Keys.OemSemicolon&&code<=Keys.Oemtilde)||(code>=Keys.OemOpenBrackets&&code<=Keys.OemQuotes)||
           code==Keys.OemBackslash||code==Keys.Insert||code==Keys.Delete||code==Keys.Back||
           code==Keys.Enter||code==Keys.Space)return null;
        return "请按下完整的组合键，或使用 F8 等功能键。";
    }
    static string Name(Keys code) {
        if(code>=Keys.D0&&code<=Keys.D9)return (code-Keys.D0).ToString();
        if(code>=Keys.NumPad0&&code<=Keys.NumPad9)return "Num"+(code-Keys.NumPad0);
        switch(code) {
            case Keys.None:return "…";
            case Keys.Enter:return "Enter";
            case Keys.Back:return "Back";
            case Keys.Delete:return "Del";
            case Keys.Insert:return "Ins";
            case Keys.PageUp:return "PgUp";
            case Keys.PageDown:return "PgDn";
            case Keys.PrintScreen:return "PrtSc";
            case Keys.Left:return "←";
            case Keys.Up:return "↑";
            case Keys.Right:return "→";
            case Keys.Down:return "↓";
            case Keys.Add:return "Num+";
            case Keys.Subtract:return "Num-";
            case Keys.Multiply:return "Num*";
            case Keys.Divide:return "Num/";
            case Keys.Decimal:return "Num.";
            case Keys.Separator:return "Num,";
            case Keys.OemSemicolon:return ";";
            case Keys.Oemplus:return "=";
            case Keys.Oemcomma:return ",";
            case Keys.OemMinus:return "-";
            case Keys.OemPeriod:return ".";
            case Keys.OemQuestion:return "/";
            case Keys.Oemtilde:return "\u0060";
            case Keys.OemOpenBrackets:return "[";
            case Keys.OemPipe:case Keys.OemBackslash:return "\\";
            case Keys.OemCloseBrackets:return "]";
            case Keys.OemQuotes:return "'";
            default:return code.ToString();
        }
    }
    internal static string Format(Keys key) {
        if(key==Keys.None)return "未设置";
        return ((key&Keys.Control)!=0?"Ctrl + ":"")+((key&Keys.Alt)!=0?"Alt + ":"")+
               ((key&Keys.Shift)!=0?"Shift + ":"")+Name(key&Keys.KeyCode);
    }
}

// Only the focused control processes key messages. The live hotkey stays registered until Save.
internal sealed class ShortcutBox : Control {
    internal Keys Value {get; private set;}
    internal string Error {get; private set;}
    readonly ActionButton clear;
    Keys pending;
    bool winDown;
    internal ShortcutBox(Keys value,Rectangle bounds,ToolTip tip) {
        SetStyle(ControlStyles.Selectable|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                 ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        Bounds=bounds;BackColor=Color.White;TabStop=true;ImeMode=ImeMode.Disable;
        AccessibleName="全局快捷键";AccessibleRole=AccessibleRole.Text;
        AccessibleDescription="按下组合键或功能键，按退格键清空";
        Cursor=Cursors.IBeam;
        clear=new ActionButton(Tool.Close,"",Rectangle.Empty,
            delegate{Focus();Choose(Keys.None);}){Bare=true,TabStop=false,AccessibleName="清空快捷键"};
        Controls.Add(clear);PositionClear();
        tip.SetToolTip(clear,clear.AccessibleName);
        Choose(value);
    }
    void PositionClear(){
        if(clear==null)return;
        int inset=(int)Math.Round(4*Art.Scale(this)),side=Math.Max(0,Height-2*inset);
        clear.Bounds=new Rectangle(Width-side-inset,inset,side,side);
    }
    protected override void OnParentChanged(EventArgs e){base.OnParentChanged(e);PositionClear();}
    protected override void OnResize(EventArgs e){base.OnResize(e);PositionClear();}
    internal void Choose(Keys key) {
        string problem=Hotkeys.Problem(key);
        if(problem==null)Value=key;
        ShowStatus(Keys.None,problem);
    }
    internal void Conflict() {
        ShowStatus(Keys.None,"这组快捷键已被占用或无法注册，请换一组。");
        Focus();
    }
    void ShowStatus(Keys held,string error) {
        pending=held;Error=error;
        Text=Hotkeys.Format(held==Keys.None?Value:held);
        clear.Visible=held==Keys.None&&Value!=Keys.None;
        Invalidate();
        if(Parent!=null)Parent.Invalidate();
    }
    internal bool Record(Keys key) {
        Keys code=key&Keys.KeyCode,mod=Hotkeys.Modifier(code);
        if(key==Keys.Tab||key==(Keys.Shift|Keys.Tab)||key==Keys.Enter||key==Keys.Escape||
           key==(Keys.Alt|Keys.F4))return false;
        if(code==Keys.LWin||code==Keys.RWin)winDown=true;
        if(winDown)ShowStatus(Keys.None,"Win 组合键留给系统使用，请换一组。");
        else if(mod!=Keys.None)ShowStatus((key&Hotkeys.Modifiers)|mod,null);
        else if(key==Keys.Back||key==Keys.Delete)Choose(Keys.None);
        else Choose(key);
        return true;
    }
    internal void Release(Keys key) {
        Keys code=key&Keys.KeyCode;
        if(code==Keys.LWin||code==Keys.RWin)winDown=false;
        // Some keyboards only send a key-up message for Print Screen.
        if(code==Keys.PrintScreen&&!winDown)Choose(key);
        else if(pending!=Keys.None&&Hotkeys.Modifier(code)!=Keys.None)
            ShowStatus(key&Hotkeys.Modifiers,null);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
        return Record(keyData)||base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void OnKeyUp(KeyEventArgs e) {
        Release(e.KeyData);e.Handled=true;base.OnKeyUp(e);
    }
    protected override void OnGotFocus(EventArgs e) {
        base.OnGotFocus(e);Invalidate();if(Parent!=null)Parent.Invalidate();
    }
    protected override void OnLostFocus(EventArgs e) {
        winDown=false;ShowStatus(Keys.None,Error);base.OnLostFocus(e);
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g=e.Graphics;Art.Quality(g);
        float u=Art.Scale(this);
        Art.Stroke(g,new RectangleF(u,u,Width-2*u,Height-2*u),5*u,
            Error!=null?Art.Red:Focused?Art.Accent:Color.FromArgb(207,207,207),u);
        RectangleF line=new RectangleF(12*u,0,Width-50*u,Height);
        Art.Label(g,Text,line,14*u,Value==Keys.None&&pending==Keys.None?Art.Muted:Art.Ink,false,StringAlignment.Near);
    }
}
}
