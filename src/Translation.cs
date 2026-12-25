using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QingJie {
internal partial class Editor {
    internal bool TranslateOnSelect;
    Translation translation;
    Reading sourceLines;
    bool originalShown;
    Bitmap translated;
    List<Mark> overlays;
    bool TranslatedVisible {get{return translation!=null&&!originalShown&&translated!=null;}}
    void AutoTranslate(){
        if(!TranslateOnSelect||!chosen)return;
        TranslateOnSelect=false;
        BeginInvoke(new Action(delegate{if(!IsDisposed&&chosen)Do(Tool.Translate);}));
    }
    internal async Task TranslateBox(bool? direction=null){
        if(working||!chosen||box.IsEmpty)return;
        SelectTool(Tool.Move);BeginRead(Tool.Translate);
        try{
            Reading lines=sourceLines;
            if(lines==null)using(Bitmap cropped=Images.Copy(layers.Canvas,box)){
                lines=await Task.Run(delegate{return Recognition.ReadForTranslation(cropped);});
            }
            if(IsDisposed||Disposing)return;
            if(lines.Strings.Count==0){Notice("没有识别到文字，请框选更清晰的内容");return;}
            Translation result=await Offline.Run(this,lines.Strings,direction,lines.Boxes);
            if(IsDisposed||Disposing)return;
            ShowTranslation(lines,result);
        }catch(OperationCanceledException){}
        catch(Exception ex){
            if(!IsDisposed)Notice("翻译未完成  "+ex.GetBaseException().Message);
        }finally{EndRead();}
    }
    static Color NearbyBackground(Bitmap bitmap,Rectangle r){
        // The common edge color resists punctuation and glyphs near the OCR bounds.
        var counts=new Dictionary<int,int>();
        int most=0;Color result=Color.White;
        for(int i=0;i<24;i++)for(int edge=0;edge<4;edge++){
            int x=edge<2?r.X+(i*r.Width)/24:edge==2?r.Left-2:r.Right+2;
            int y=edge>=2?r.Y+(i*r.Height)/24:edge==0?r.Top-2:r.Bottom+2;
            Color c=bitmap.GetPixel(Art.Clamp(x,0,bitmap.Width-1),Art.Clamp(y,0,bitmap.Height-1));
            int key=(c.R>>4)*256+(c.G>>4)*16+(c.B>>4),n;
            counts.TryGetValue(key,out n);counts[key]=++n;
            if(n>most){result=Color.FromArgb(c.R,c.G,c.B);most=n;}
        }
        return result;
    }
    // Both the capture overlay and the independent viewer use the same local line coordinates.
    internal static List<Mark> PaintTranslation(Bitmap source,Reading lines,Translation result,Point offset){
        var marks=new List<Mark>();
        Rectangle clip=new Rectangle(Point.Empty,source.Size);
        for(int i=0;i<lines.Boxes.Count;i++){
            if(string.IsNullOrWhiteSpace(result.Lines[i])||lines.TextOnImage(i).Trim()==result.Lines[i].Trim())continue;
            Rectangle r=lines.Boxes[i];
            if(r.Width<=0||r.Height<=0||!clip.IntersectsWith(r))continue;
            Color bg=NearbyBackground(source,r);
            // Windows OCR line coordinates may sit a few pixels above the baseline.
            int padX=Math.Max(3,r.Height/5),padY=Math.Max(2,r.Height/7);
            Rectangle cover=r;cover.Inflate(padX,padY);
            cover.Width+=Math.Max(2,r.Height/3);
            cover.Height+=Math.Max(2,r.Height/8);
            cover=Rectangle.Intersect(cover,clip);
            int end=Math.Min(clip.Right,cover.Right+Math.Max(24,r.Width));
            foreach(Rectangle other in lines.Boxes){
                if(other==r||other.Width<=0||other.Height<=0)continue;
                if(other.Bottom>r.Top&&other.Top<r.Bottom){
                    // Padding must not erase a neighbouring column, even if it has no overlay.
                    if(other.Left>=r.Right){
                        end=Math.Min(end,other.Left-3);
                        cover.Width=Math.Min(cover.Width,Math.Max(r.Right,other.Left-1)-cover.Left);
                    }else if(other.Right<=r.Left&&other.Right>cover.Left){
                        int left=Math.Min(r.Left,other.Right+1);
                        cover=Rectangle.FromLTRB(left,cover.Top,cover.Right,cover.Bottom);
                    }
                }
                if(other.Top>=r.Bottom&&other.Left<r.Right&&other.Right>r.Left)cover.Height=Math.Min(cover.Height,other.Top-cover.Top);
            }
            if(cover.Width<=0||cover.Height<=0)continue;
            // Extend a translated line only when the extra area looks blank.
            int right=cover.Right;
            while(right<end){
                bool empty=true;
                for(int y=cover.Top;y<cover.Bottom;y+=Math.Max(1,cover.Height/14)){
                    Color c=source.GetPixel(right,y);
                    if(Math.Abs(c.R-bg.R)+Math.Abs(c.G-bg.G)+Math.Abs(c.B-bg.B)>60){empty=false;break;}
                }
                if(!empty)break;right++;
            }
            int textWidth=right-cover.Left;
            if(textWidth<Mark.MinTranslationWidth)continue;
            Color ink=bg.GetBrightness()<.53f?Color.White:Color.FromArgb(25,25,25);
            cover.Offset(offset);
            marks.Add(new Mark{Kind=Tool.Translate,Color=ink,Background=bg,A=cover.Location,Mode=i,
                B=new Point(cover.Right,cover.Bottom),Width=textWidth,
                Content=result.Lines[i],Number=r.Height});
        }
        using(Graphics g=Graphics.FromImage(source)){
            g.TranslateTransform(-offset.X,-offset.Y);
            foreach(Mark m in marks)m.Draw(g,source);
        }
        return marks;
    }
    internal void ShowTranslation(Reading lines,Translation result){
        List<Mark> marks;
        Bitmap ready=Images.Copy(layers.Canvas,box);
        try{
            marks=PaintTranslation(ready,lines,result,box.Location);
            if(marks.Count==0){
                EndTranslation(false);
                Notice("没有可替换的文字，请重新选择中英文区域");return;
            }
            if(translated!=null)translated.Dispose();
            translated=ready;ready=null;
        }finally{if(ready!=null)ready.Dispose();}
        translation=result;sourceLines=lines;originalShown=false;overlays=marks;
        current=Tool.Move;marked=-1;status="";hoverReady=false;hoverButton=null;LayoutBar();Invalidate();
    }
    bool CorrectTranslation(Point p){
        if(!TranslatedVisible)return false;
        foreach(Mark line in overlays){
            Rectangle bounds=line.Bounds;bounds.Width=line.Width;
            if(!bounds.Contains(p))continue;
            using(Correction dialog=new Correction(line.Content)){
                if(dialog.ShowDialog(this)==DialogResult.OK){
                    string[] corrected=(string[])translation.Lines.Clone();
                    corrected[line.Mode]=dialog.Value.Replace("\r"," ").Replace("\n"," ");
                    ShowTranslation(sourceLines,new Translation{Lines=corrected,FromEnglish=translation.FromEnglish});
                }
            }
            return true;
        }
        return false;
    }
    void EndTranslation(bool apply){
        if(translation==null)return;
        if(apply&&!originalShown){
            var next=new List<Mark>(layers.Items);next.AddRange(overlays);layers.Commit(next);
        }
        translation=null;sourceLines=null;overlays=null;originalShown=false;
        if(translated!=null)translated.Dispose();translated=null;
        hoverButton=null;hoverReady=false;LayoutBar();Invalidate();
    }
    bool TranslateModeKey(Keys k) {
        if(k==Keys.Escape){EndTranslation(false);return true;}
        if(k==Keys.Space||k==(Keys.Control|Keys.Shift|Keys.T)){Do(Tool.Original);return true;}
        if(k==(Keys.Control|Keys.R)){Do(Tool.Ocr);return true;}
        if(k==(Keys.Control|Keys.Shift|Keys.C)){Do(Tool.CopyText);return true;}
        if(k==Keys.Enter||k==(Keys.Control|Keys.C)){Do(Tool.Ok);return true;}
        if(k==(Keys.Control|Keys.S)){Do(Tool.Save);return true;}
        if(k==(Keys.Control|Keys.T)){Do(Tool.Pin);return true;}
        if(k==(Keys.Control|Keys.Z)){EndTranslation(false);return true;}
        for(int i=0;i<letters.Length;i++)if(k==letters[i]){Do(shortcuts[i]);return true;}
        if(k==Keys.L)Do(Tool.Long);
        return true;
    }
}
}
