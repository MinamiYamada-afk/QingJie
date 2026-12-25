using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QingJie {
internal partial class Tests {
    static void TileLabel(Graphics g,string text,int x,int y){
        Art.Label(g,text,new Rectangle(x,y,1250,50),24,Art.Ink,false,StringAlignment.Near);
    }
    static void CheckOcrSeams(){
        const string wide="Please check your details before saving this document.";
        const string chinese="请检查账户信息，确认无误后再提交该申请。";
        using(var b=new Bitmap(4450,275,PixelFormat.Format32bppRgb)){
            using(Graphics g=Graphics.FromImage(b)){
                g.Clear(Color.White);Art.Quality(g);
                TileLabel(g,"Left column header",90,18);TileLabel(g,"Right column header",3930,18);
                TileLabel(g,"Left column footer",90,160);TileLabel(g,"Right column footer",3930,160);
                TileLabel(g,wide,3500,90);TileLabel(g,chinese,3560,212);
            }
            Reading data=Recognition.ReadForTranslation(b);
            Verify(data.Strings.Count==6&&data.Strings[2]==wide&&data.Strings[5]==chinese,"Reassemble English and Chinese split across horizontal OCR tiles");
            Verify(data.Boxes.Count==6&&data.Boxes[0].Left<data.Boxes[1].Left&&data.Boxes[1].Top<data.Boxes[2].Top,"Read wide captures top to bottom across columns");
            Verify(data.Words.Count==data.Boxes.Count&&data.Words.All(row=>row.Count>0),"Keep selection coordinates for joined rows");
        }
        using(var b=new Bitmap(438,4210,PixelFormat.Format32bppRgb)){
            using(Graphics g=Graphics.FromImage(b)){
                g.Clear(Color.White);Art.Quality(g);
                TileLabel(g,"The first line",10,15);TileLabel(g,"The middle line",10,3746);
                TileLabel(g,"The middle line",10,3900);TileLabel(g,"The last line",10,4072);
            }
            Reading data=Recognition.ReadForTranslation(b);
            Verify(data.Strings.SequenceEqual(new[]{"The first line","The middle line","The middle line","The last line"}),"Deduplicate seam detections, preserve identical text in two real rows");
        }
        using(var b=new Bitmap(2950,19,PixelFormat.Format32bppRgb)){
            using(Graphics g=Graphics.FromImage(b)){
                g.Clear(Color.White);Art.Quality(g);
                Art.Label(g,"Save changes",new Rectangle(2400,0,300,19),13,Art.Ink,false,StringAlignment.Near);
            }
            var r=Recognition.ReadForTranslation(b);
            Verify(r.Plain=="Save changes"&&r.Boxes[0].Left>=2400&&r.Boxes[0].Bottom<=b.Height,"Long single-line crop with remapped coordinates");
        }
    }
    static void CheckProtectedText(){
        string[] source={"Go to https://example.com/docs","Contact test@example.com","Order ID AB-001","Check 12345",
            "Payment $19.50","金额 88 元","Use version v1.4.2","Meet at 09:30",@"Read D:\Docs\paper.txt"};
        string[] altered={"浏览 https://example.com/docs-new","联系 test@example.com.cn","订单号 AB-001-A","确认 12345.50",
            "付款 $19.500","Amount $ 88 yuan","版本 v1.4.2.2","时间 09:30:59",@"阅读 D:\Docs\paper.txt.bak"};
        string[] expected={"https://example.com/docs","test@example.com","AB-001","12345","$19.50","88 yuan","v1.4.2","09:30",@"D:\Docs\paper.txt"};
        var model=new Dictionary<string,string>();
        for(int i=0;i<source.Length;i++)model[source[i].Replace("88 元","88 yuan")]=altered[i];
        var actual=new TranslationPlan(source).Execute((en,input)=>Task.FromResult(
            input.Select(line=>model.ContainsKey(line)?model[line]:"translated").ToArray())).GetAwaiter().GetResult();
        for(int i=0;i<expected.Length;i++)
            Verify(actual.Lines[i]=="translated "+expected[i],"Reject modified token or suffix: "+expected[i]);
        var data=new Reading();data.Strings.Add("AB-OO1");data.Boxes.Add(new Rectangle(10,10,110,22));
        var fixedText=data.WithText(new[]{"AB-001"}).WithText(new[]{"AB-001"});
        using(var image=new Bitmap(220,80)){
            var result=new Translation{Lines=new[]{"AB-001"}};
            Verify(Editor.PaintTranslation(image,fixedText,result,Point.Empty).Count==1,"Retain corrected identifier when returning to the editor");
            result.Lines[0]="AB-OO1";
            Verify(Editor.PaintTranslation(image,fixedText,result,Point.Empty).Count==0,"Do not paint over matching original pixels");
        }
    }
    static void CheckOcrAndDirections(){
        using(var sample=new Bitmap(565,175,PixelFormat.Format32bppRgb)){
            using(Graphics g=Graphics.FromImage(sample)){
                g.Clear(Color.White);Art.Quality(g);
                var gray=Color.FromArgb(191,191,191);
                Art.Label(g,"项目进度",new Rectangle(21,6,520,56),35,gray,true,StringAlignment.Near);
                Art.Label(g,"请在关闭窗口前保存文件。",new Rectangle(21,68,520,44),25,gray,false,StringAlignment.Near);
                Art.Label(g,"订单编号 AB-2088，金额 98.50 元",new Rectangle(21,124,520,35),14,gray,false,StringAlignment.Near);
            }
            Reading r=Recognition.ReadForTranslation(sample);
            Verify(r.Strings.Count==3&&r.Strings[0]=="项目进度","Low-contrast heading and complete line count");
            Verify(r.Plain.Contains("关闭窗口前保存文件"),"Distinguish 口 from 囗");
            Verify(r.Plain.Contains("AB-2088")&&r.Plain.Contains("98.50"),"Identifier and decimal on a small line");
            var selection=new TextSelection(r,r.Plain,null);
            Verify(selection.Rows.Count==3&&selection.Rows.All(row=>new Rectangle(Point.Empty,sample.Size).Contains(row.Box)),"Detected boxes stay inside the input");
            Verify(selection.Rows.All(row=>row.X.SequenceEqual(row.X.OrderBy(v=>v))&&row.X[0]>=row.Box.Left&&row.X.Last()<=row.Box.Right),"Selection advances monotonically");
            if(r.Strings.Count==3){
                string[] changed=r.Strings.ToArray();
                changed[1]="手动更正";
                Reading corrected=r.WithText(changed);
                Verify(corrected.Words[0].Count>0&&corrected.Words[1].Count==0&&r.Strings[1]!=changed[1],"Edited rows discard stale character positions only");
            }
        }
        using(var small=new Bitmap(355,19,PixelFormat.Format32bppRgb)){
            using(Graphics g=Graphics.FromImage(small)){
                g.Clear(Color.FromArgb(30,32,35));Art.Quality(g);
                Art.Label(g,"Download complete.",new Rectangle(8,0,335,19),13,Color.White,false,StringAlignment.Near);
            }
            Reading r=Recognition.ReadForTranslation(small);
            Verify(r.Plain=="Download complete.","Narrow dark selection below the old 20-pixel threshold");
            Verify(r.Words.SelectMany(z=>z).All(w=>new Rectangle(Point.Empty,small.Size).Contains(w.Box)),"Small-image word boxes remap to original pixels");
        }
        using(var dark=new Bitmap(455,80,PixelFormat.Format32bppRgb)){
            using(Graphics g=Graphics.FromImage(dark)){
                g.Clear(Color.FromArgb(31,32,33));Art.Quality(g);
                Art.Label(g,"文件夹中有 128 张图片",new Rectangle(24,10,400,30),12,Color.White,false,StringAlignment.Near);
                Art.Label(g,"设备ID128与版本号",new Rectangle(24,40,400,30),12,Color.White,false,StringAlignment.Near);
            }
            Reading r=Recognition.ReadForTranslation(dark);
            Verify(r.Strings.Contains("文件夹中有 128 张图片"),"Keep small Han-number word gaps");
            Verify(r.Strings.Contains("设备ID128与版本号"),"Keep compact serial and Han boundaries joined");
            Console.WriteLine(r.Plain);
        }
        Verify(!TranslationPlan.IsEnglish("仅限 Windows 11")&&!TranslationPlan.IsEnglish("打开 https://example.com/help"),"A name or a link does not override Chinese");
        Verify(TranslationPlan.IsEnglish("Click the button to open 设置"),"English instructions with a Chinese label");
        var input=new[]{"保存文件","", "Open the folder","ABC-0019","https://example.com/docs?id=42","user@example.com","Ctrl + Shift + T","v1.4.2","09:30","  Save as…","98.50 元"};
        Func<bool,List<string>,Task<string[]>> fake=(en,batch)=>Task.FromResult(batch.Select(s=>(en?"ZH ":"EN ")+s).ToArray());
        var lines=new TranslationPlan(input).Execute(fake).GetAwaiter().GetResult().Lines;
        Verify(lines.Length==input.Length&&lines[0]=="EN 保存文件"&&lines[2]=="ZH Open the folder","Per-row automatic direction and original order");
        Verify(lines[1]==""&&lines.Skip(3).Take(6).SequenceEqual(input.Skip(3).Take(6)),"Blank, contact, hotkey, version and time rows stay literal");
        Verify(lines[9].Trim()=="另存为…"&&lines[10]=="98.50 yuan","Standalone command and amount");
        var manual=new TranslationPlan(input,true).Execute(fake).GetAwaiter().GetResult();
        Verify(manual.FromEnglish&&manual.Lines[0]==input[0]&&manual.Lines[2]==lines[2],"Explicit direction overrides language detection");
        string[] risky={"订单 AB-123 金额 13.20 元","Visit https://example.org/a?x=42 now","Email help@example.org","Open QJ0001", "文件编号 123456"};
        var safe=new TranslationPlan(risky).Execute((en,batch)=>Task.FromResult(batch.Select(s=>s=="文件编号 123456"?"file 9123456":"lost").ToArray())).GetAwaiter().GetResult();
        Verify(safe.Lines[0].Contains("AB-123")&&safe.Lines[0].Contains("13.20 yuan")&&!safe.Lines[0].Contains("$"),"Restore literals when a model drops amounts or IDs");
        Verify(safe.Lines[1].Contains("https://example.org/a?x=42")&&safe.Lines[2].Contains("help@example.org")&&safe.Lines[3].Contains("QJ0001"),"Fallback restores URL, email and serial number");
        Verify(safe.Lines[4].Contains("123456")&&!safe.Lines[4].Contains("9123456"),"Longer unrelated number is not an exact match");
        var rows=new[]{"Please save your changes","before closing this window."};
        var rects=new[]{new Rectangle(15,10,300,20),new Rectangle(15,36,320,20)};
        var wrapped=new TranslationPlan(rows,null,rects).Execute((en,list)=>{
            Verify(en&&list.Count==1&&list[0]==string.Join(" ",rows),"Translate a wrapped sentence with context");
            return Task.FromResult(new[]{"请在关闭此窗口前保存您的更改。"});
        }).GetAwaiter().GetResult();
        Verify(wrapped.Lines.All(s=>s.Length>0)&&string.Concat(wrapped.Lines)=="请在关闭此窗口前保存您的更改。","Redistribute without dropping a character");
        rects[1]=new Rectangle(15,110,320,20);
        var apart=new TranslationPlan(rows,null,rects).Execute(fake).GetAwaiter().GetResult();
        Verify(apart.Lines[1]=="ZH "+rows[1],"Do not merge unrelated distant labels");
    }

    static async Task CheckTranslationQuality(Form host){
        string[] source={"项目进度","Save your changes before closing the window.","仅限 Windows 11","订单编号 AB-2088，金额 98.50 元",
            "Download complete. Click to open the folder.","Do not delete this file.","请勿关闭计算机。","Visit https://example.org/docs for help.",
            "请发送到 help@example.com 以确认。","请在 2026-12-25 09:30 前完成。","12345678","", "Please save your changes","before closing this window."};
        Rectangle[] boxes=new Rectangle[source.Length];
        for(int i=0;i<boxes.Length;i++)boxes[i]=new Rectangle(20,i*50,370,22);
        boxes[13].Y=boxes[12].Y+30;
        var mixed=await Offline.Run(host,source,null,boxes);
        string[] t=mixed.Lines;
        for(int i=0;i<t.Length;i++)Console.WriteLine(source[i]+" => "+t[i]);
        Verify(t.Length==source.Length&&Regex.IsMatch(t[0],"project",RegexOptions.IgnoreCase)&&t[1].Contains("保存")&&t[1].Contains("窗口"),"Bilingual image translates both directions");
        Verify(t[2].Contains("Windows 11")&&Regex.IsMatch(t[2],"only",RegexOptions.IgnoreCase),"Product name inside a Chinese restriction");
        Verify(t[3].Contains("AB-2088")&&t[3].Contains("98.50 yuan")&&!t[3].Contains("$"),"Real model keeps order ID and yuan");
        Verify(t[4].Contains("下载")&&t[4].Contains("完成")&&!t[4].Contains("完整版"),"Completed status is not a full-version download");
        Verify(Regex.IsMatch(t[5],"勿|不要|不能|不得|禁止")&&Regex.IsMatch(t[6],@"\bnot\b|n't",RegexOptions.IgnoreCase),"Negation survives translation in both directions");
        Verify(t[7].Contains("https://example.org/docs")&&t[8].Contains("help@example.com"),"Real model preserves links and emails");
        Verify(t[9].Contains("2026-12-25")&&t[9].Contains("09:30")&&t[10]==source[10]&&t[11]=="","Date, time, number and blank line");
        string joined=t[12]+t[13];
        Verify(t[12].Length>0&&t[13].Length>0&&joined.Contains("保存")&&joined.IndexOf("关闭")>=0&&joined.IndexOf("关闭")<joined.IndexOf("保存"),"Wrapped English sentence keeps Chinese clause order");
        var read=new Reading();
        read.Strings.Add("失误");read.Boxes.Add(new Rectangle(20,10,200,30));
        using(var image=new Bitmap(360,64))
        using(var view=new ReviewWindow(image,read)){
            IntPtr window=view.Handle;
            view.Body.Text="手动\r\n修改";
            bool rejected=false;
            try{await view.SwitchTranslation();}catch(InvalidOperationException){rejected=true;}
            Verify(rejected&&view.Result==null&&view.Body.Text=="手动\r\n修改","Changed row count never sends the old OCR text");
            view.Body.Text="打开文件";
            await view.SwitchTranslation();
            Verify(view.CorrectedSource.Plain=="打开文件"&&Regex.IsMatch(view.Result.Plain,"open",RegexOptions.IgnoreCase),"Translate the edited source");
            view.TogglePanel();view.Body.Text="Open a file";
            Verify(view.ApplyCorrections()&&view.Result.Plain=="Open a file","Apply corrected translation to the returned image");
            await view.SwitchTranslation();await view.SwitchTranslation();
            Verify(view.Body.Text=="Open a file","Translation correction survives switching views");
        }
    }
}
}
