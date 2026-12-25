using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
class MakeIcon {
    // A literal reduction loses the white brackets at tray sizes. Snap them
    // to the pixel grid and use a single notch on the small feather.
    static Bitmap SmallArtwork(int n){
        Bitmap small=new Bitmap(n*8,n*8);
        using(Graphics g=Graphics.FromImage(small)){
            g.ScaleTransform(small.Width/16f,small.Height/16f);
            DrawSmall(g,n);
        }
        return small;
    }
    static void DrawSmall(Graphics g,int n){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        using(GraphicsPath tile=new GraphicsPath())
        using(LinearGradientBrush fill=new LinearGradientBrush(new Rectangle(0,0,16,16),
            Color.FromArgb(0,210,159),Color.FromArgb(0,76,140),51f)){
            tile.AddArc(0,0,7.5f,7.5f,180,90);tile.AddArc(8.5f,0,7.5f,7.5f,270,90);
            tile.AddArc(8.5f,8.5f,7.5f,7.5f,0,90);tile.AddArc(0,8.5f,7.5f,7.5f,90,90);
            tile.CloseFigure();g.FillPath(fill,tile);
        }
        float edge=n==16?2.5f:n==20?2.4f:8f/3;
        using(Pen stroke=new Pen(Color.White,n==16?1.55f:1.38f))
        using(GraphicsPath corner=new GraphicsPath())
        using(Matrix turn=new Matrix()){
            stroke.StartCap=stroke.EndCap=LineCap.Round;
            corner.AddLine(edge,5.25f,edge,edge+1.25f);
            corner.AddArc(edge,edge,2.5f,2.5f,180,90);
            corner.AddLine(edge+1.25f,edge,5.25f,edge);
            turn.RotateAt(90,new PointF(8,8));
            for(int i=0;i<4;i++){g.DrawPath(stroke,corner);corner.Transform(turn);}
        }
        using(GraphicsPath feather=new GraphicsPath()){
            feather.AddBezier(4.3f,12,5.6f,9.2f,4.3f,6.4f,11.7f,4.15f);
            feather.AddBezier(11.7f,4.15f,11.9f,7.45f,11.2f,8.4f,8.9f,8.85f);
            feather.AddLine(8.9f,8.85f,10.7f,8.95f);
            feather.AddBezier(10.7f,8.95f,9.35f,10.9f,6.8f,10f,4.3f,12);
            feather.CloseFigure();g.FillPath(Brushes.White,feather);
            feather.Reset();
            feather.AddBezier(4.95f,11.18f,6.4f,8.15f,8.4f,6.88f,10.4f,5.96f);
            feather.AddBezier(10.4f,5.96f,8.8f,7.4f,7.8f,8.8f,4.95f,11.18f);
            using(Brush cut=new SolidBrush(Color.FromArgb(0,122,135)))g.FillPath(cut,feather);
        }
    }
    // .NET Framework's Icon(Stream, size) can treat compressed small icons as
    // raw pixels. Use 32-bit DIBs with transparency masks for the UI sizes.
    static void WriteFrame(Bitmap icon,MemoryStream data){
        int n=icon.Width;
        if(n==256){icon.Save(data,ImageFormat.Png);return;}
        int maskStride=((n+31)/32)*4;
        byte[] row=new byte[n*4],mask=new byte[n*maskStride];
        using(BinaryWriter w=new BinaryWriter(data,System.Text.Encoding.UTF8,true)){
            w.Write(40);w.Write(n);w.Write(n*2); // color bitmap plus AND mask
            w.Write((ushort)1);w.Write((ushort)32);w.Write(0);w.Write(n*n*4);
            w.Write(0);w.Write(0);w.Write(0);w.Write(0);
            BitmapData bits=icon.LockBits(new Rectangle(0,0,n,n),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try{
                for(int y=0;y<n;y++){
                    Marshal.Copy(IntPtr.Add(bits.Scan0,(n-1-y)*bits.Stride),row,0,row.Length);
                    for(int x=0;x<n;x++)if(row[x*4+3]==0)mask[y*maskStride+x/8]|=(byte)(128>>(x%8));
                    w.Write(row);
                }
            }finally{icon.UnlockBits(bits);}
            w.Write(mask);
        }
    }
    static void Main(string[] args) {
        int[] sizes={16,20,24,28,32,36,40,48,56,60,64,72,80,96,128,256};
        using(Bitmap artwork=new Bitmap(args[0]))
        using(BinaryWriter file=new BinaryWriter(File.Create(args[1]))) {
            if(artwork.Width!=artwork.Height||artwork.Width<256)
                throw new InvalidDataException("Expected square icon artwork at least 256 px wide");
            file.Write((ushort)0);file.Write((ushort)1);file.Write((ushort)sizes.Length);
            int offset=6+sizes.Length*16;
            using(MemoryStream body=new MemoryStream()) {
                foreach(int n in sizes) using(Bitmap small=n<=24?SmallArtwork(n):null)
                using(Bitmap icon=new Bitmap(n,n)) using(MemoryStream data=new MemoryStream()) {
                    using(Graphics g=Graphics.FromImage(icon)){
                        Bitmap source=small??artwork;
                        g.CompositingMode=CompositingMode.SourceCopy;
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                        g.DrawImage(source,new Rectangle(0,0,n,n),0,0,source.Width,source.Height,GraphicsUnit.Pixel);
                    }
                    WriteFrame(icon,data);int len=(int)data.Length;
                    file.Write((byte)n);file.Write((byte)n);file.Write((ushort)0);
                    file.Write((ushort)1);file.Write((ushort)32);file.Write(len);file.Write(offset);
                    data.WriteTo(body);offset+=len;
                }
                file.Write(body.ToArray());
            }
        }
    }
}
