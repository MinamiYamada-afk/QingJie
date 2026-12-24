using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

namespace QingJie {
internal static class Stickers {
    internal const int First=10, Symbols=90, End=119;
    internal static readonly string[] Names=(
        "微笑 大笑 喜欢 墨镜 难过 调皮 爱心 对勾 叉号 星星 "+
        "微笑 撇嘴 色 发呆 得意 流泪 害羞 闭嘴 睡 大哭 "+
        "尴尬 发怒 调皮 呲牙 惊讶 难过 囧 抓狂 吐 偷笑 "+
        "愉快 白眼 傲慢 困 惊恐 憨笑 悠闲 咒骂 疑问 嘘 "+
        "晕 疯了 骷髅 敲打 再见 擦汗 抠鼻 鼓掌 坏笑 右哼哼 "+
        "鄙视 委屈 快哭了 阴险 亲亲 可怜 笑脸 生病 脸红 破涕为笑 "+
        "恐惧 失望 无语 嘿哈 捂脸 奸笑 机智 皱眉 耶 吃瓜 "+
        "加油 汗 天啊 Emm 社会社会 旺柴 好的 打脸 哇 翻白眼 "+
        "666 让我看看 叹气 苦涩 裂开 嘴唇 爱心 心碎 拥抱 强 "+
        "弱 握手 胜利 抱拳 勾引 拳头 OK 合十 啤酒 咖啡 "+
        "蛋糕 玫瑰 凋谢 菜刀 炸弹 便便 月亮 太阳 庆祝 礼物 "+
        "红包 发 福 烟花 爆竹 猪头 跳跳 发抖 转圈").Split(' ');
    const int Side=128;
    static readonly Lazy<Bitmap[]> atlas=new Lazy<Bitmap[]>(Load);
    static Bitmap[] Load(){
        Bitmap[] result=new Bitmap[End-First];
        using(Stream data=Assembly.GetExecutingAssembly().GetManifestResourceStream("stickers.bin"))
        using(BinaryReader input=new BinaryReader(data)){
            for(int i=0;i<result.Length;i++){
                int length=input.ReadInt32();
                if(length<=0||length>131072)throw new InvalidDataException("表情资源不完整");
                using(MemoryStream stream=new MemoryStream(input.ReadBytes(length)))
                using(Bitmap decoded=new Bitmap(stream)){
                    if(decoded.Width!=Side||decoded.Height!=Side)throw new InvalidDataException("表情尺寸不正确");
                    result[i]=new Bitmap(Side,Side,PixelFormat.Format32bppPArgb);
                    using(Graphics canvas=Graphics.FromImage(result[i]))canvas.DrawImageUnscaled(decoded,0,0);
                }
            }
        }
        return result;
    }
    internal static void Draw(Graphics g,RectangleF r,int index){
        GraphicsState saved=g.Save();
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(atlas.Value[index-First],r,new RectangleF(0,0,Side,Side),GraphicsUnit.Pixel);
        g.Restore(saved);
    }
}

internal partial class Editor {
    static readonly string[] tabs={"表情","手势与物品","简笔"};
    static readonly int[] starts={Stickers.First,Stickers.Symbols,0},counts={80,29,10};
    int faceTab,faceRow,faceMax;
    bool facesExpanded;
    void OpenFaces(){
        facesExpanded=true;faceTab=Mode<Stickers.First?2:Mode<Stickers.Symbols?0:1;
        faceRow=(Mode-starts[faceTab])/10;LayoutBar();Invalidate();
    }
    void FoldFaces(){facesExpanded=false;LayoutBar();Invalidate();}
    void ScrollFaces(int delta){
        faceRow=Art.Clamp(faceRow+delta,0,faceMax);
        hoverReady=false;hoverButton=null;LayoutBar();Invalidate();
    }
    void LayoutFaces(Rectangle monitor,int center){
        int pad=D(6),header=D(38),bottom=monitor.Bottom-tools.Bottom-2*pad,top=tools.Top-monitor.Top-2*pad;
        int cell=Math.Min(D(44),(monitor.Width-4*pad)/10);
        int rows=(counts[faceTab]+9)/10;
        int height=header+rows*cell+pad;
        bool below=bottom>=height||bottom>=top;
        int room=below?bottom:top;
        if(facesExpanded){
            cell=Math.Max(D(26),Math.Min(cell,Math.Max(D(34),(room-header-pad)/rows)));
            rows=Math.Max(1,Math.Min(rows,(room-header-pad)/cell));
        }
        faceMax=(counts[faceTab]+9)/10-rows;
        faceRow=Art.Clamp(faceRow,0,faceMax);
        int w=facesExpanded?10*cell+2*pad:D(151);
        int h=facesExpanded?header+rows*cell+pad:header;
        int x=Art.Clamp(center-w/2,monitor.Left+pad,monitor.Right-w-pad);
        int y=below?tools.Bottom+pad:tools.Top-h-pad;
        y=Art.Clamp(y,monitor.Top+pad,monitor.Bottom-h-pad);
        palette=new Rectangle(x,y,w,h);
        for(int i=0;i<3;i++)buttons.Add(new ButtonZone{Group=1,Rect=new Rectangle(x+w-pad-(3-i)*D(27),y,D(27),header),Value=i,Title=new[]{"小","中","大"}[i]});
        int left=x+pad;
        if(!facesExpanded){
            buttons.Add(new ButtonZone{Group=7,Rect=new Rectangle(left,y,D(52),header),Title="更换表情"});return;
        }
        int available=w-2*pad-D(81)-(faceMax>0?D(52):0);
        for(int i=0;i<3;i++){
            int span=Math.Min(available*(i==1?44:28)/100,D(i==1?94:60));
            buttons.Add(new ButtonZone{Group=5,Rect=new Rectangle(left,y,span,header),Title=tabs[i],Value=i});
            left+=span;
        }
        if(faceMax>0)for(int i=0;i<2;i++){
            buttons.Add(new ButtonZone{Group=6,Rect=new Rectangle(x+w-pad-D(133-i*26),y,D(26),header),
                Title=i==0?"上一页":"下一页",Value=i==0?-rows:rows,Disabled=i==0?faceRow==0:faceRow==faceMax});
        }
        for(int i=0;i<rows*10&&i+faceRow*10<counts[faceTab];i++){
            int id=starts[faceTab]+faceRow*10+i;
            buttons.Add(new ButtonZone{Group=3,Rect=new Rectangle(x+pad+i%10*cell,y+header+i/10*cell,cell,cell),Value=id,Title=Stickers.Names[id]});
        }
    }
    void PaintFaceButton(Graphics g,ButtonZone z,bool hot){
        Rectangle r=z.Rect;int cx=r.X+r.Width/2,cy=r.Y+r.Height/2;
        r.Inflate(-D(2),-D(2));
        if(hot)Art.Fill(g,r,D(5),Color.FromArgb(242,242,242));
        if(z.Group==5){
            bool active=faceTab==z.Value;
            Art.Label(g,z.Title,r,D(13),active?Art.Accent:Art.Muted,active);
            if(active)Art.Fill(g,new Rectangle(cx-D(11),r.Bottom-D(3),D(22),D(2)),D(1),Art.Bright);
        }else if(z.Group==6){
            Art.Icon(g,z.Value<0?Tool.Up:Tool.Down,new Rectangle(cx-D(9),cy-D(9),D(18),D(18)),z.Disabled?Color.Silver:Art.Muted);
        }else{
            bool fold=z.Group==7;
            if(fold){
                Art.Icon(g,Tool.Drop,new Rectangle(cx+D(7),cy-D(8),D(16),D(16)),Art.Muted);
                cx-=D(8);
            }
            int id=fold?Mode:z.Value;
            int n=Math.Min(r.Height,D(22));
            Mark.Face(g,new Rectangle(cx-n/2,cy-n/2,n,n),id);
        }
    }
    void ChooseFace(ButtonZone z){
        if(z.Group==7){OpenFaces();return;}
        if(z.Group==6){ScrollFaces(z.Value);return;}
        if(z.Group==5){faceTab=z.Value;faceRow=0;LayoutBar();Invalidate();return;}
        Mode=z.Value;FoldFaces();
    }
}
}
