using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace QingJie {
internal partial class Tests {
    // One comparison per reference row. Keep case, punctuation and whitespace.
    static int MeasurePage(StreamWriter log,string label,string[] expected,int size,bool dark=false,bool faint=false,bool bold=false){
        int h=size*2+6,correct=0;
        using(var image=new Bitmap(1080,h*expected.Length+20,PixelFormat.Format32bppRgb)){
            using(Graphics g=Graphics.FromImage(image)){
                g.Clear(dark?Color.FromArgb(31,32,33):Color.White);Art.Quality(g);
                Color ink=dark?Color.White:faint?Color.FromArgb(191,191,191):Art.Ink;
                for(int i=0;i<expected.Length;i++)
                    Art.Label(g,expected[i],new Rectangle(24,10+i*h,image.Width-40,h),size,ink,bold,StringAlignment.Near);
            }
            var timer=Stopwatch.StartNew();
            Reading data=Recognition.ReadForTranslation(image);
            timer.Stop();
            for(int i=0;i<expected.Length;i++){
                var pieces=new List<string>();
                for(int j=0;j<data.Boxes.Count;j++){
                    Rectangle box=data.Boxes[j];
                    if((box.Y+box.Height/2-10)/h==i)pieces.Add(data.Strings[j]);
                }
                string value=string.Join(" ",pieces);
                if(value==expected[i])correct++;
                log.WriteLine("{0}\t{1}\t{2}\t{3}",label,i+1,expected[i],value);
            }
            Console.WriteLine("{0}  {1}/{2}  {3} ms",label,correct,expected.Length,timer.ElapsedMilliseconds);
        }
        return correct;
    }
    static int MeasureOcr(){
        string[] chinese={
            "项目进度",
            "明天上午九点开会。",
            "请在关闭窗口前保存文件。",
            "数据已同步，请勿重复提交。",
            "文件夹中有 128 张图片",
            "订单编号 AB-2088，金额 98.50 元",
            "下周五下午三点提交工作报告。",
            "启动应用程序，检查网络连接",
            "天气预报：多云转晴，气温 22℃",
            "点击“设置”打开通知权限。",
            "发送邮件至 help@example.com",
            "系统版本 Windows 11 专业版"
        };
        string[] english={
            "Project update",
            "The meeting starts at nine tomorrow.",
            "Please save your changes before closing this window.",
            "Download complete. Click to open the folder.",
            "Total: $45.90   Ref: QJ-9081",
            "Visit https://example.com/docs for help.",
            "Save changes",
            "Do not turn off your computer.",
            "Sign in with your email address.",
            "Version 1.4.2 is available.",
            "Your order will arrive in 3 days.",
            "Meeting at 09:30 on Friday."
        };
        string[] otherChinese={
            "正在加载，请稍候…",
            "报销金额为 1,275.30 元",
            "车辆将在 5 分钟内到达。",
            "本地存储空间不足",
            "新建文件夹",
            "打开开发者选项并重新启动。",
            "更改已生效，下次登录时自动同步。",
            "周六 14:20 到 16:05",
            "注意事项（请仔细阅读）",
            "注册后可以立即体验免费服务",
            "重要通知：请勿将验证码告知他人！",
            "账户余额 68.00 元"
        };
        string[] otherEnglish={
            "Settings and privacy",
            "Product details",
            "Update available",
            "Enter the code sent to your email.",
            "A new version will be installed.",
            "You do not have permission to edit this file.",
            "Battery health: 96%",
            "We could not connect to the server.",
            "Check-in closes at 17:45.",
            "Your payment has been received.",
            "Can't sign in?",
            "This action cannot be undone."
        };
        using(var log=new StreamWriter(@"build\ocr-quality.tsv",false,Encoding.UTF8)){
            log.WriteLine("Group\tRow\tExpected\tActual");
            int first=MeasurePage(log,"zh25",chinese,25)+MeasurePage(log,"zh35",chinese,35,bold:true)
                +MeasurePage(log,"zh14",chinese,14)+MeasurePage(log,"zh12dark",chinese,12,dark:true)
                +MeasurePage(log,"zh16grey",chinese,16,faint:true)+MeasurePage(log,"en20",english,20)
                +MeasurePage(log,"en12dark",english,12,dark:true);
            int second=MeasurePage(log,"zh19",otherChinese,19)+MeasurePage(log,"zh28",otherChinese,28,bold:true)
                +MeasurePage(log,"zh13",otherChinese,13)+MeasurePage(log,"zh15dark",otherChinese,15,dark:true)
                +MeasurePage(log,"zh17grey",otherChinese,17,faint:true)+MeasurePage(log,"en16",otherEnglish,16)
                +MeasurePage(log,"en15dark",otherEnglish,15,dark:true);
            Console.WriteLine("Exact rows: {0}/84 + {1}/84 = {2}/168",first,second,first+second);
        }
        return 0;
    }
}
}
