using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using QingJie;
class MakeIcon {
    static void Main(string[] args) {
        int[] sizes={16,20,24,32,40,48,64,128,256};
        using(BinaryWriter file=new BinaryWriter(File.Create(args[0]))) {
            file.Write((ushort)0);file.Write((ushort)1);file.Write((ushort)sizes.Length);
            int offset=6+sizes.Length*16;
            using(MemoryStream body=new MemoryStream()) {
                foreach(int n in sizes) using(Bitmap icon=new Bitmap(n,n)) using(MemoryStream data=new MemoryStream()) {
                    using(Graphics g=Graphics.FromImage(icon)) Art.Logo(g,new Rectangle(0,0,n,n));
                    icon.Save(data,ImageFormat.Png);int len=(int)data.Length;
                    file.Write((byte)n);file.Write((byte)n);file.Write((ushort)0);
                    file.Write((ushort)1);file.Write((ushort)32);file.Write(len);file.Write(offset);
                    data.WriteTo(body);offset+=len;
                }
                file.Write(body.ToArray());
            }
        }
    }
}
