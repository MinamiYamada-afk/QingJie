using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Windows.AI.MachineLearning;
using Windows.Storage.Streams;

namespace QingJie {
// Windows OCR locates the rows. Re-read horizontal text from the original pixels,
// leaving the original reading available on systems without a compatible WinML.
internal sealed class LineRecognizer {
    static readonly object gate=new object();
    static LineRecognizer instance;
    static bool unavailable;
    readonly LearningModelSession session;
    readonly string inputName,outputName;
    readonly string[] alphabet;
    readonly float[] scores;

    LineRecognizer(){
        using(Stream resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("ocr.onnx"))
        using(var stream=new InMemoryRandomAccessStream()){
            using(var writer=new DataWriter(stream)){
                byte[] bytes=new byte[resource.Length];
                int n=0;
                while(n<bytes.Length){
                    int k=resource.Read(bytes,n,bytes.Length-n);
                    if(k==0)throw new EndOfStreamException();
                    n+=k;
                }
                writer.WriteBytes(bytes);
                var op=writer.StoreAsync();
                try{
                    while(op.Status==Windows.Foundation.AsyncStatus.Started)System.Threading.Thread.Sleep(1);
                    if(op.GetResults()!=n)throw new IOException("OCR model");
                }finally{op.Close();writer.DetachStream();}
            }
            stream.Seek(0);
            using(var model=LearningModel.LoadFromStream(RandomAccessStreamReference.CreateFromStream(stream))){
                inputName=model.InputFeatures[0].Name;outputName=model.OutputFeatures[0].Name;
                // Index zero is the CTC blank. The final class is a plain space.
                alphabet=("\n"+model.Metadata["character"]+"\n ").Split('\n');
                scores=new float[alphabet.Length];
                session=new LearningModelSession(model,new LearningModelDevice(LearningModelDeviceKind.Cpu));
            }
        }
    }
    internal static void Refine(Bitmap image,Reading reading){
        if(reading.Boxes.Count==0)return;
        lock(gate){
            if(unavailable)return;
            if(instance==null){
                try{instance=new LineRecognizer();}
                catch(Exception ex){Trace.WriteLine(ex);unavailable=true;return;}
            }
            var timer=Stopwatch.StartNew();
            for(int i=0;i<reading.Boxes.Count&&timer.ElapsedMilliseconds<5000;i++){
                Rectangle box=reading.Boxes[i];
                if(box.Height<5||box.Width<box.Height||box.Width>box.Height*44)continue;
                if(!Regex.IsMatch(reading.Strings[i],@"[A-Za-z0-9\u3400-\u9fff]"))continue;
                try{instance.ReadLine(image,reading,i);}
                catch(Exception ex){Trace.WriteLine(ex);break;}
            }
        }
    }
    void ReadLine(Bitmap image,Reading reading,int index){
        Rectangle box=reading.Boxes[index],crop=box;
        crop.Inflate(Math.Max(3,box.Height/3),Math.Max(2,box.Height/7));
        crop.Intersect(new Rectangle(Point.Empty,image.Size));
        int width=Math.Max(16,(int)Math.Round(crop.Width*48.0/crop.Height));
        int stride=(width+7)/8*8;
        byte[] pixels;
        using(Bitmap part=Images.Copy(image,crop))
        using(Bitmap resized=Images.Resize(part,width,48))pixels=Recognition.Pixels(resized);
        int plane=stride*48;
        float[] data=new float[3*plane];
        for(int y=0;y<48;y++)for(int x=0;x<width;x++){
            int p=(y*width+x)*4,k=y*stride+x;
            for(int c=0;c<3;c++)data[c*plane+k]=pixels[p+c]/127.5f-1;
        }
        var binding=new LearningModelBinding(session);
        using(var input=TensorFloat.CreateFromArray(new long[]{1,3,48,stride},data)){
            binding.Bind(inputName,input);
            try{
                var output=session.Evaluate(binding,"");
                using(var tensor=(TensorFloat)output.Outputs[outputName]){
                    if(tensor.Shape.Count!=3||tensor.Shape[2]!=alphabet.Length)return;
                    Decode(tensor,reading,index,crop,width,stride);
                }
            }finally{binding.Clear();}
        }
    }

    // Copy a single time step at a time, rather than allocating a multi-MB
    // probability matrix for every row. The buffer is valid only inside Decode.
    [ComImport,Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMemoryBufferByteAccess {void GetBuffer(out IntPtr ptr,out uint capacity);}
    void Decode(TensorFloat tensor,Reading reading,int index,Rectangle crop,int width,int stride){
        int steps=checked((int)tensor.Shape[1]);
        var positions=new List<float>();
        var tokens=new List<string>();
        double sum=0;int last=0;
        using(var memory=tensor.CreateReference()){
            IntPtr ptr;uint capacity;
            ((IMemoryBufferByteAccess)memory).GetBuffer(out ptr,out capacity);
            int length=scores.Length*sizeof(float);
            if(ptr==IntPtr.Zero||capacity<(long)length*steps)return;
            for(int t=0;t<steps;t++){
                Marshal.Copy(IntPtr.Add(ptr,t*length),scores,0,scores.Length);
                int best=0;
                for(int j=1;j<scores.Length;j++)if(scores[j]>scores[best])best=j;
                if(best!=0&&best!=last){
                    sum+=scores[best];
                    tokens.Add(alphabet[best]);
                    positions.Add(crop.X+(t+.5f)*stride/steps*crop.Width/width);
                }
                last=best;
            }
        }
        string original=reading.Strings[index];
        string value=string.Concat(tokens).Trim();
        double confidence=sum/Math.Max(1,tokens.Count);
        if(value.Length==0||confidence<.83||value==original)return;
        if(value.Length*2<original.Replace(" ","").Length)return;
        // A clear numeric row should not turn into prose or lose a digit.
        if(Regex.IsMatch(original,@"^[0-9 ]{4,}$")&&
            (!Regex.IsMatch(value,@"^[0-9 ]+$")||value.Replace(" ","").Length!=original.Replace(" ","").Length))return;
        var words=new List<WordBox>();
        Rectangle box=reading.Boxes[index];
        if(tokens.Count>box.Width)return;
        int left=box.Left;
        for(int t=0;t<tokens.Count;t++){
            int remaining=tokens.Count-1-t;
            int right=remaining==0?box.Right:Art.Clamp((int)Math.Round((positions[t]+positions[t+1])/2),left+1,box.Right-remaining);
            if(tokens[t]!=" ")words.Add(new WordBox{Text=tokens[t],Box=Rectangle.FromLTRB(left,box.Top,right,box.Bottom)});
            left=right;
        }
        for(int i=words.Count-1;i>0;i--)if(words[i-1].Text=="°"&&words[i].Text=="℃"){
            words[i].Box=Rectangle.Union(words[i-1].Box,words[i].Box);
            words.RemoveAt(i-1);
        }
        value=Spacing(words,reading.Words[index],box.Height);
        if(value.Length==0||value==original)return;
        reading.Strings[index]=value;
        reading.Words[index]=words;
    }
    static int Script(char c){
        if(c>=0x3400&&c<=0x9fff)return 1;
        if(c>='0'&&c<='9')return 2;
        if(c>='A'&&c<='Z'||c>='a'&&c<='z')return 3;
        return 0;
    }
    // CTC sometimes omits spaces at script boundaries. Only put them back if
    // the independent word boxes also show an actual gap at that position.
    static string Spacing(List<WordBox> words,List<WordBox> detected,int height){
        var text=new StringBuilder();
        int quotes=0;
        bool curved=false;
        foreach(var word in words)if(word.Text=="“"||word.Text=="”"||word.Text=="\""){
            quotes++;curved|=word.Text!="\"";
        }
        bool open=true;
        for(int i=0;i<words.Count;i++){
            WordBox w=words[i];
            if(curved&&quotes%2==0&&(w.Text=="“"||w.Text=="”"||w.Text=="\"")){
                w.Text=open?"“":"”";open=!open;
            }
            if(i>0){
                WordBox old=words[i-1];
                int a=Script(old.Text[0]),b=Script(w.Text[0]);
                int spaces=w.Box.Left>old.Box.Right?1:0;
                if((a!=0&&b!=0&&a!=b)||spaces>0){
                    int x=(old.Box.Right+w.Box.Left)/2;
                    for(int j=1;j<detected.Count;j++){
                        int l=detected[j-1].Box.Right,r=detected[j].Box.Left;
                        // Rounding both edges outwards from a 2x detection can
                        // shrink the gap by one pixel. Allow this only for Han
                        // boundaries, never inside a compact Latin identifier.
                        double gap=height*.29;
                        if((a==1||b==1)&&height<18)gap=Math.Max(3,gap-1);
                        if(r-l<gap||Math.Abs(x-(l+r)/2)>height*.36)continue;
                        spaces=spaces>0&&r-l>=height*.84?Math.Min(4,(int)Math.Round((r-l)*3.0/height)):1;
                        break;
                    }
                }
                text.Append(' ',spaces);
            }
            text.Append(w.Text);
        }
        return text.ToString();
    }
}
}
