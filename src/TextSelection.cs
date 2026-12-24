using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace QingJie {
// Offsets are UTF-16 positions in the editable document, independent of soft wraps and zoom.
internal sealed class TextSelection {
    internal sealed class Row {
        internal int Start,Length;
        internal Rectangle Box;
        internal float[] X;
        internal int[] Elements;
        internal int Position(float x){
            for(int i=0;i<Elements.Length;i++){
                int left=Elements[i],right=i+1==Elements.Length?Length:Elements[i+1];
                if(x<(X[left]+X[right])*.5f)return Start+left;
            }
            return Start+Length;
        }
    }
    internal readonly List<Row> Rows=new List<Row>();
    static float Weight(char c){
        if(c>=0x2e80||char.IsSurrogate(c))return 1;
        if(char.IsWhiteSpace(c)||"ijlI.,:;!'|".IndexOf(c)>=0)return .27f;
        if("MWmw@".IndexOf(c)>=0)return .88f;
        return char.IsUpper(c)?.65f:.56f;
    }
    static void Divide(float[] x,string text,int start,int end,float left,float right){
        if(start>=end)return;
        float sum=0;
        for(int i=start;i<end;i++)sum+=Weight(text[i]);
        float fraction=0;
        for(int i=start;i<end;i++){
            x[i]=left+(right-left)*fraction/sum;fraction+=Weight(text[i]);
        }
        x[end]=right;
    }
    static float[] Letters(string text,Rectangle box,List<WordBox> words){
        float[] x=new float[text.Length+1];int at=0;float pos=box.Left;
        if(words!=null)foreach(WordBox word in words){
            if(string.IsNullOrEmpty(word.Text))continue;
            int i=text.IndexOf(word.Text,at,StringComparison.Ordinal);
            if(i<0||word.Box.Right<=pos)continue;
            int end=i+word.Text.Length;
            float left=Math.Max(pos,word.Box.Left);
            if(i==at&&at>0)left=(pos+left)/2;
            Divide(x,text,at,i,pos,left);
            Divide(x,text,i,end,left,word.Box.Right);
            at=end;pos=word.Box.Right;
        }
        Divide(x,text,at,text.Length,pos,box.Right);
        return x;
    }
    internal TextSelection(Reading reading,string text,List<Mark> translation){
        string[] lines=text.Split(new[]{Environment.NewLine},StringSplitOptions.None);
        if(lines.Length!=reading.Boxes.Count)return;
        int start=0;
        var translated=new Dictionary<int,Mark>();
        if(translation!=null)foreach(Mark m in translation)translated[m.Mode]=m;
        for(int i=0;i<lines.Length;i++){
            string line=lines[i];
            if(line.Length>0){
                Mark m;
                bool overlay=translated.TryGetValue(i,out m)&&!m.TranslatedText.IsEmpty;
                Rectangle r=overlay?m.TranslatedText:reading.Boxes[i];
                List<WordBox> words=!overlay&&i<reading.Words.Count&&reading.Strings[i]==line?reading.Words[i]:null;
                Rows.Add(new Row{Start=start,Length=line.Length,Box=r,X=Letters(line,r,words),Elements=StringInfo.ParseCombiningCharacters(line)});
            }
            start+=line.Length+Environment.NewLine.Length;
        }
    }
    internal Row Find(PointF p,bool nearest){
        Row found=null;double best=double.MaxValue;
        foreach(Row row in Rows){
            Rectangle b=row.Box;
            float dy=Math.Max(0,Math.Max(b.Top-p.Y,p.Y-b.Bottom));
            float dx=Math.Max(0,Math.Max(b.Left-p.X,p.X-b.Right));
            if(!nearest&&(dy>Math.Max(3,b.Height*.23f)||dx>Math.Max(4,b.Height*.4f)))continue;
            double distance=dy*dy*10000+dx*dx+(p.Y-b.Top-b.Height*.5f)*(p.Y-b.Top-b.Height*.5f)*.02;
            if(distance<best){best=distance;found=row;}
        }
        return found;
    }
    internal List<RectangleF> Regions(int first,int length){
        List<RectangleF> boxes=new List<RectangleF>();
        if(length<=0)return boxes;
        foreach(Row row in Rows){
            int a=Math.Max(0,first-row.Start),b=Math.Min(row.Length,first+length-row.Start);
            if(b<=a)continue;
            float dy=Math.Max(1,row.Box.Height*.08f);
            boxes.Add(RectangleF.FromLTRB(row.X[a],row.Box.Top-dy,row.X[b],row.Box.Bottom+dy));
        }
        return boxes;
    }
}

// The native edit control still owns composition, clipboard, caret and keyboard navigation.
// Paint the linked range when focus is on the picture, using the control's actual wrapped lines.
internal sealed class ReviewText : TextBox {
    internal Action SelectionUpdated;
    int lastStart=-1,lastLength=-1;
    internal void RefreshSelection(){
        int start=SelectionStart,length=SelectionLength;
        if(start==lastStart&&length==lastLength)return;
        lastStart=start;lastLength=length;
        if(SelectionUpdated!=null)SelectionUpdated();
        Invalidate();
    }
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if(!IsHandleCreated||IsDisposed)return;
        switch(m.Msg){
            case 0x201: case 0x202: case 0x203: case 0x100: case 0x101: case 0xB1:
                RefreshSelection();break;
            case 0x200:if(Capture)RefreshSelection();break;
            case 0xF:case 0x318:
                if(!Focused&&SelectionLength>0){
                    using(Graphics g=m.Msg==0x318&&m.WParam!=IntPtr.Zero?Graphics.FromHdc(m.WParam):CreateGraphics())PaintLinked(g);
                }
                break;
        }
    }
    void PaintLinked(Graphics g){
        int start=SelectionStart,end=start+SelectionLength;
        int at=Math.Max(start,GetFirstCharIndexFromLine(GetLineFromCharIndex(GetCharIndexFromPosition(Point.Empty))));
        string value=Text;
        var flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.PreserveGraphicsClipping;
        using(Brush fill=new SolidBrush(Color.FromArgb(170,232,195))){
            while(at<end&&at<value.Length){
                if(value[at]=='\r'||value[at]=='\n'){at++;continue;}
                int line=GetLineFromCharIndex(at);
                int first=GetFirstCharIndexFromLine(line),next=GetFirstCharIndexFromLine(line+1);
                if(next<=at)next=value.Length;
                int stop=Math.Min(next,end);
                while(stop>at&&(value[stop-1]=='\n'||value[stop-1]=='\r'))stop--;
                if(stop<=at){at=next;continue;}
                Point left=GetPositionFromCharIndex(at);
                if(left.Y>=Height)break;
                if(left.Y+Font.Height>0&&first>=0){
                    Point tail=GetPositionFromCharIndex(stop-1);
                    int right=stop<next?GetPositionFromCharIndex(stop).X:0;
                    if(right<=tail.X)right=tail.X+TextRenderer.MeasureText(g,value.Substring(stop-1,1),Font,Size.Empty,flags).Width;
                    Rectangle region=new Rectangle(left.X,left.Y,Math.Max(1,right-left.X),Font.Height);
                    var state=g.Save();g.SetClip(region,System.Drawing.Drawing2D.CombineMode.Intersect);
                    g.FillRectangle(fill,region);
                    TextRenderer.DrawText(g,value.Substring(first,next-first).TrimEnd('\r','\n'),Font,GetPositionFromCharIndex(first),ForeColor,flags);
                    g.Restore(state);
                }
                at=next;
            }
        }
    }
}
}
