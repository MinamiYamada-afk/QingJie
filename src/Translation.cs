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
        working=true;Cursor=Cursors.WaitCursor;marked=-1;
        Notice("正在本地识别文字…",true);
        try{
            Reading lines=sourceLines;
            if(lines==null)using(Bitmap cropped=Images.Copy(layers.Canvas,box)){
                lines=await Task.Run(delegate{return Recognition.ReadForTranslation(cropped);});
            }
            if(IsDisposed||Disposing)return;
            if(lines.Strings.Count==0){Notice("没有识别到文字，请框选更清晰的内容");return;}
            Notice("正在离线翻译…",true);
            Translation result=await Offline.Run(this,lines.Strings,direction);
            if(IsDisposed||Disposing)return;
            ShowTranslation(lines,result);
        }catch(OperationCanceledException){}
        catch(Exception ex){
            if(!IsDisposed)Notice("翻译未完成  "+ex.GetBaseException().Message);
        }finally{working=false;if(!IsDisposed){CursorAt(mouse);Invalidate();}}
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
    internal void ShowTranslation(Reading lines,Translation result){
        var marks=new List<Mark>();
        Rectangle clip=new Rectangle(Point.Empty,box.Size);
        using(Bitmap source=Images.Copy(layers.Canvas,box)){
            for(int i=0;i<lines.Boxes.Count;i++){
                if(lines.Strings[i].Trim()==result.Lines[i]||string.IsNullOrWhiteSpace(result.Lines[i]))continue;
                Rectangle r=lines.Boxes[i];
                Color bg=NearbyBackground(source,r);
                // Windows OCR line coordinates may sit a few pixels above the baseline.
                int padX=Math.Max(3,r.Height/5),padY=Math.Max(2,r.Height/7);
                Rectangle cover=r;cover.Inflate(padX,padY);
                cover.Width+=Math.Max(2,r.Height/3);
                cover.Height+=Math.Max(2,r.Height/8);
                cover=Rectangle.Intersect(cover,clip);
                int end=Math.Min(clip.Right,cover.Right+Math.Max(24,r.Width));
                foreach(Rectangle other in lines.Boxes){
                    if(other==r)continue;
                    if(other.Left>=r.Right&&other.Bottom>r.Top&&other.Top<r.Bottom){
                        end=Math.Min(end,other.Left-3);
                        cover.Width=Math.Min(cover.Width,Math.Max(1,other.Left-cover.Left-1));
                    }
                    if(other.Top>=r.Bottom&&other.Left<r.Right&&other.Right>r.Left)cover.Height=Math.Min(cover.Height,other.Top-cover.Top);
                }
                if(cover.IsEmpty)continue;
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
                Color ink=bg.GetBrightness()<.53f?Color.White:Color.FromArgb(25,25,25);
                cover.Offset(box.Location);
                marks.Add(new Mark{Kind=Tool.Translate,Color=ink,Background=bg,A=cover.Location,Mode=i,
                    B=new Point(cover.Right,cover.Bottom),Width=Math.Max(1,right+box.Left-cover.X),
                    Content=result.Lines[i],Number=r.Height});
            }
            if(marks.Count==0){Notice("没有可替换的文字，请重新选择中英文区域");return;}
            using(Graphics g=Graphics.FromImage(source)){
                g.TranslateTransform(-box.Left,-box.Top);
                foreach(Mark m in marks)m.Draw(g,source);
            }
            Bitmap ready=Images.Copy(source);
            if(translated!=null)translated.Dispose();
            translated=ready;
        }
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
    void LayoutTranslation(Rectangle a,Rectangle monitor) {
        Tool[] order={Tool.Translate,Tool.Original,Tool.CopyText,Tool.Edit,Tool.Save,Tool.Pin,Tool.Cancel,Tool.Ok};
        int[] widths={108,60,78,56,35,35,35,35};
        string[] tips={"切换中英方向",originalShown?"显示译文":"显示原文","复制译文  Ctrl+Shift+C","继续标注当前画面","另存图片  Ctrl+S","置顶在桌面  Ctrl+T","返回选区  Esc","复制当前图片  Enter"};
        float ratio=Math.Min(1,(monitor.Width-20f)/D(474));
        int pad=D(5),gap=D(8),height=D(38),length=2*pad+2*gap;
        for(int i=0;i<widths.Length;i++){widths[i]=D(widths[i]*ratio);length+=widths[i];}
        int x=Art.Clamp(a.Right-length,monitor.Left+gap,monitor.Right-gap-length);
        int y=a.Bottom+gap;
        if(y+height>monitor.Bottom-gap)y=a.Top>monitor.Top+height+gap?a.Top-height-gap:monitor.Bottom-height-gap;
        y=Art.Clamp(y,monitor.Top+gap,monitor.Bottom-gap-height);
        tools=new Rectangle(x,y,length,height);x+=pad;
        for(int i=0;i<order.Length;i++){
            if(i==1||i==4){separators.Add(x+gap/2);x+=gap;}
            buttons.Add(new ButtonZone{Tool=order[i],Title=tips[i],Rect=new Rectangle(x,y+pad,widths[i],height-2*pad)});
            x+=widths[i];
        }
    }
    bool DrawTranslationButton(Graphics g,ButtonZone z){
        string text=null;
        if(z.Tool==Tool.Translate)text=translation.Title;
        if(z.Tool==Tool.Original)text=originalShown?"看译文":"看原文";
        if(z.Tool==Tool.CopyText)text="复制译文";
        if(z.Tool==Tool.Edit)text="编辑";
        if(text==null)return false;
        Art.Label(g,text,z.Rect,D(13),z.Tool==Tool.CopyText?Color.FromArgb(6,157,79):Art.Ink);
        return true;
    }
    bool TranslateModeKey(Keys k) {
        if(k==Keys.Escape){EndTranslation(false);return true;}
        if(k==Keys.Space){Do(Tool.Original);return true;}
        if(k==(Keys.Control|Keys.Shift|Keys.C)){Do(Tool.CopyText);return true;}
        if(k==Keys.Enter||k==(Keys.Control|Keys.C)){Do(Tool.Ok);return true;}
        if(k==(Keys.Control|Keys.S)){Do(Tool.Save);return true;}
        if(k==(Keys.Control|Keys.T)){Do(Tool.Pin);return true;}
        if(k==(Keys.Control|Keys.Z)){EndTranslation(false);return true;}
        return true;
    }
}
}
