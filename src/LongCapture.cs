using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QingJie {
// All rectangles are in the editor's client coordinates, including on monitors left of the primary.
internal sealed class ScrollLayout {
    internal readonly Rectangle Bar,Hint,Track;
    internal readonly bool Overlap;
    readonly float scale;
    int D(int n){return (int)Math.Round(n*scale);}
    internal ScrollLayout(Rectangle box,Rectangle monitor,float units){
        scale=units;
        Rectangle a=Rectangle.Intersect(box,monitor);
        Rectangle bounds=Rectangle.Inflate(monitor,-D(8),-D(8));
        int gap=D(10),w=D(176),h=D(40);
        int right=bounds.Right-a.Right-gap,left=a.Left-bounds.Left-gap;
        int above=a.Top-bounds.Top-gap,below=bounds.Bottom-a.Bottom-gap;
        int x=Art.Clamp(a.Right-w,bounds.Left,bounds.Right-w);
        int y;
        if(below>=h)y=a.Bottom+gap;
        else if(above>=h)y=a.Top-h-gap;
        else {
            y=Art.Clamp(a.Bottom-h-gap,bounds.Top,bounds.Bottom-h);
            if(right>=w)x=a.Right+gap;
            else if(left>=w)x=a.Left-gap-w;
            else x=Art.Clamp(a.Right-w-gap,bounds.Left,bounds.Right-w);
        }
        Bar=new Rectangle(x,y,w,h);
        int hintWidth=Math.Min(bounds.Width,D(244)),hintHeight=D(24);
        x=Art.Clamp(a.Left,bounds.Left,bounds.Right-hintWidth);
        if(above>=hintHeight) y=a.Top-hintHeight-D(4);
        else if(below>=hintHeight)y=a.Bottom+gap+D(6);
        else y=bounds.Top;
        Hint=new Rectangle(x,y,hintWidth,hintHeight);
        if(Hint.IntersectsWith(Bar)){
            int newY=Bar.Top<a.Top?Bar.Top-hintHeight-D(4):Bar.Bottom+D(4);
            if(newY<bounds.Top||newY+hintHeight>bounds.Bottom)newY=Bar.Top<a.Top?a.Bottom+gap:bounds.Top;
            Hint.Y=Art.Clamp(newY,bounds.Top,bounds.Bottom-hintHeight);
        }
        int ideal=Math.Min(box.Width,Art.Clamp((int)Math.Round(box.Width*.4),D(144),D(360)));
        int min=Math.Min(ideal,D(152));
        bool useRight=right>=min||right>=left;
        int space=useRight?right:left;
        int width=Math.Min(ideal,space);
        int cap=Art.Clamp(a.Bottom,bounds.Top+D(96),bounds.Bottom);
        bool side=space>=D(100);
        if(side){
            x=useRight?a.Right+gap:a.Left-gap-width;
        }else{
            // Wide selections can still use the margin above or below the page.
            width=Math.Min(ideal,bounds.Width/3);
            x=bounds.Right-width;
            if(above>=D(150)){
                cap=Math.Min(a.Top-gap,Bar.Top-gap);
                if(Hint.IntersectsWith(Rectangle.FromLTRB(x,bounds.Top,x+width,cap)))cap=Hint.Top-gap;
            }else if(below>=D(150)){
                bounds.Y=Math.Max(Bar.Bottom+gap,a.Bottom+gap);
                cap=monitor.Bottom-D(8);
            }else{
                width=Math.Min(width,Math.Max(D(120),bounds.Width/5));
                x=bounds.Right-width;
            }
        }
        Rectangle track=Rectangle.FromLTRB(x,bounds.Top,x+width,cap);
        // Keep the largest contiguous interval, including the space below a top toolbar.
        Rectangle first=Bar.Top<=Hint.Top?Bar:Hint,second=Bar.Top<=Hint.Top?Hint:Bar;
        int top=track.Top,best=0,start=top;
        foreach(Rectangle obstacle in new[]{first,second}){
            if(!track.IntersectsWith(obstacle))continue;
            int available=obstacle.Top-gap-top;
            if(available>best){best=available;start=top;}
            top=Math.Max(top,obstacle.Bottom+gap);
        }
        if(track.Bottom-top>best){best=track.Bottom-top;start=top;}
        track=new Rectangle(track.Left,start,track.Width,best);
        if(track.Height>D(40)){
            int fit=Math.Max(1,(int)((double)track.Height*box.Width/box.Height));
            if(fit<track.Width){
                if(!side||!useRight)track.X=track.Right-fit;
                track.Width=fit;
            }
            Track=track;
        }else Track=Rectangle.Empty;
        Overlap=Bar.IntersectsWith(box)||Hint.IntersectsWith(box)||Track.IntersectsWith(box);
    }
    // Keep the preview width constant. Once the track is full, follow the visible part of the page.
    internal Rectangle Preview(Size image,int viewTop,int viewHeight,out Rectangle source){
        source=Rectangle.Empty;
        if(Track.IsEmpty)return Rectangle.Empty;
        int rows=Math.Min(image.Height,Math.Max(1,(int)Math.Round(Track.Height*(double)image.Width/Track.Width)));
        int top=Art.Clamp(viewTop+viewHeight-rows,0,image.Height-rows);
        source=new Rectangle(0,top,image.Width,rows);
        int height=Math.Min(Track.Height,Math.Max(1,(int)Math.Round(rows*(double)Track.Width/image.Width)));
        return new Rectangle(Track.Left,Track.Bottom-height,Track.Width,height);
    }
}

internal partial class Editor {
    readonly Timer scrollTimer=new Timer{Interval=32};
    Bitmap scrollFrame,previewImage;
    Task<int> pendingScroll;
    Size capturedSize;
    Stitcher stitch;
    bool scrolling {get{return stitch!=null;}}
    internal Bitmap LongImage;
    Rectangle preview;
    ScrollLayout scrollLayout;
    string scrollError;
    bool atLimit;

    void BeginScroll(){
        Rectangle monitor=Monitor(new Point(box.Left+box.Width/2,box.Top+box.Height/2));
        if(monitor.Width<280||monitor.Height<180)monitor=ClientRectangle;
        scrollLayout=new ScrollLayout(box,monitor,units);
        if(scrollLayout.Overlap){
            uint mode;
            if(!Native.SetWindowDisplayAffinity(Handle,0x11)||!Native.GetWindowDisplayAffinity(Handle,out mode)||mode!=0x11){
                Native.SetWindowDisplayAffinity(Handle,0);
                Notice("请缩小选区，为长图预览和工具栏留出空间");return;
            }
        }
        using(Bitmap start=Images.Copy(layers.Original,box))stitch=new Stitcher(start);
        Capture=false;Cursor=Cursors.Default;current=Tool.Move;marked=-1;
        hoverTimer.Stop();hoverReady=false;hoverButton=null;
        noticeTimer.Stop();status="";
        tools=scrollLayout.Bar;palette=Rectangle.Empty;
        buttons.Clear();separators.Clear();
        Tool[] order={Tool.Edit,Tool.Save,Tool.Cancel,Tool.Ok};
        string[] tips={"编辑长图  E","保存长图  Ctrl+S","取消  Esc","完成并复制  Enter"};
        for(int i=0;i<order.Length;i++){
            Rectangle r=new Rectangle(tools.Left+D(8+i*40),tools.Top+D(4),D(40),D(32));
            buttons.Add(new ButtonZone{Tool=order[i],Title=tips[i],Rect=r});
        }
        UpdatePreview(true);
        scrollTimer.Tick+=delegate{QueueScroll();};
        if(Visible)scrollTimer.Start();
        Invalidate();
    }
    void UpdatePreview(bool first){
        Rectangle old=preview,source;
        capturedSize=stitch.Size;
        preview=scrollLayout.Preview(capturedSize,stitch.ViewTop,box.Height,out source);
        // Paint only a small, completed preview while the next frame is processed.
        if(!preview.IsEmpty){
            if(previewImage==null)previewImage=new Bitmap(scrollLayout.Track.Width,scrollLayout.Track.Height);
            using(Graphics g=Graphics.FromImage(previewImage)){
                g.InterpolationMode=InterpolationMode.Bilinear;
                g.CompositingMode=CompositingMode.SourceCopy;
                stitch.Draw(g,new Rectangle(Point.Empty,preview.Size),source);
            }
        }
        if(first||scrollLayout.Overlap&&preview!=old){
            // The opening is a real hole in the window. The application beneath it paints
            // and receives mouse input directly. Neither the shade nor the controls are stitched.
            Region visible=new Region(ClientRectangle);
            visible.Exclude(box);
            if(scrollLayout.Overlap){
                foreach(Rectangle rect in new[]{tools,scrollLayout.Hint,preview}){
                    if(!rect.IntersectsWith(box))continue;
                    using(GraphicsPath shape=Art.Rounded(rect,D(rect==tools?7:3)))visible.Union(shape);
                }
            }
            Region=visible;
        }
        if(!preview.IsEmpty)Invalidate(Rectangle.Inflate(Rectangle.Union(old.IsEmpty?preview:old,preview),D(7),D(8)));
    }
    bool CanSample(){return scrolling&&!atLimit&&Visible&&WindowState!=FormWindowState.Minimized;}
    Rectangle CaptureArea(){Rectangle area=box;area.Offset(desk.Location);return area;}
    int CaptureAndStitch(Rectangle area){
        if(scrollFrame==null)scrollFrame=new Bitmap(area.Width,area.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using(Graphics g=Graphics.FromImage(scrollFrame))g.CopyFromScreen(area.Location,Point.Empty,area.Size,CopyPixelOperation.SourceCopy);
        return stitch.Add(scrollFrame);
    }
    // One worker at a time. Never queue stale snapshots behind a slow frame.
    async void QueueScroll(){
        if(pendingScroll!=null||!CanSample())return;
        Rectangle area=CaptureArea();
        Task<int> job=pendingScroll=Task.Run(()=>CaptureAndStitch(area));
        try{
            int shift=await job;
            if(pendingScroll==job)ShowShift(shift);
        }catch(Exception ex){if(pendingScroll==job)StopSampling(ex);}
        finally{if(pendingScroll==job)pendingScroll=null;}
    }
    // Save, copy, edit and close must not race an outstanding capture. The
    // worker never waits for the UI, and its continuation checks ownership.
    void DrainScroll(bool display){
        Task<int> job=pendingScroll;
        if(job==null)return;
        pendingScroll=null;
        try{
            int shift=job.GetAwaiter().GetResult();
            if(display)ShowShift(shift);
        }catch(Exception ex){if(display)StopSampling(ex);}
    }
    void StopSampling(Exception ex){
        scrollTimer.Stop();atLimit=true;scrollError=ex.Message;Invalidate(scrollLayout.Hint);
    }
    void SampleScroll(){
        DrainScroll(true);
        if(!CanSample())return;
        try{ShowShift(CaptureAndStitch(CaptureArea()));}
        catch(Exception ex){StopSampling(ex);}
    }
    void AppendFrame(Bitmap frame){
        ShowShift(stitch.Add(frame));
    }
    void ShowShift(int shift){
        int interval=shift==0?60:32;
        if(scrollTimer.Interval!=interval)scrollTimer.Interval=interval;
        string previous=scrollError;
        scrollError=shift==int.MinValue?"未对齐，请往回滚动一点":null;
        if(previous!=scrollError)Invalidate(scrollLayout.Hint);
        if(shift!=0&&shift!=int.MinValue)UpdatePreview(false);
    }
    void ScrollAction(Tool action){
        if(action==Tool.Cancel){scrollTimer.Stop();Close();return;}
        if(action!=Tool.Edit&&action!=Tool.Save&&action!=Tool.Ok)return;
        scrollTimer.Stop();
        try{
            SampleScroll();
            if(scrollError!=null&&MessageBox.Show(this,"最后一段没有拼入，保留预览中已拼好的部分吗？",
                "滚动截图",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
            if(action==Tool.Edit){LongImage=stitch.TakeImage();}
            else if(action==Tool.Save){if(!Images.Save(this,stitch.Image))return;}
            else Images.Clip(stitch.Image);
            Finished=true;Close();
        }finally{
            if(!Finished&&!IsDisposed&&Visible&&!atLimit)scrollTimer.Start();
        }
    }
    void ScrollKey(Keys key){
        if(key==Keys.Escape)Do(Tool.Cancel);
        if(key==Keys.Enter||key==(Keys.Control|Keys.C))Do(Tool.Ok);
        if(key==(Keys.Control|Keys.S))Do(Tool.Save);
        if(key==Keys.E)Do(Tool.Edit);
    }
    void DrawScroll(Graphics g){
        g.DrawImageUnscaled(layers.Original,0,0);
        using(Brush shade=new SolidBrush(Color.FromArgb(103,9,13,17)))g.FillRectangle(shade,ClientRectangle);
        Art.Quality(g);
        using(Pen edge=new Pen(Color.FromArgb(150,255,255,255),units))
            g.DrawRectangle(edge,box.X-1,box.Y-1,box.Width+1,box.Height+1);
        if(!preview.IsEmpty&&g.IsVisible(preview)){
            GraphicsState state=g.Save();
            for(int i=4;i>0;i--){
                Rectangle shadow=Rectangle.Inflate(preview,D(i),D(i));shadow.Offset(0,D(2));
                Art.Fill(g,shadow,D(3+i),Color.FromArgb(18-i*3,10,16,22));
            }
            using(GraphicsPath frame=Art.Rounded(preview,D(3)))g.SetClip(frame,CombineMode.Intersect);
            g.DrawImage(previewImage,preview,new Rectangle(Point.Empty,preview.Size),GraphicsUnit.Pixel);
            if(preview.Contains(mouse)){
                string size=capturedSize.Width+" × "+capturedSize.Height;
                int w=Math.Min(preview.Width-D(8),D(132));
                Badge(g,size,new Rectangle(preview.Right-w-D(4),preview.Bottom-D(28),w,D(24)));
            }
            g.Restore(state);
            Art.Stroke(g,preview,D(3),Color.FromArgb(145,255,255,255),units);
        }
        Rectangle hint=scrollLayout.Hint;
        string text=scrollError??"滚动鼠标截取更多内容";
        if(hoverReady&&hoverButton!=null)text=hoverButton.Title;
        using(Font font=Art.Font(D(13))){
            hint.Width=Math.Min(hint.Width,(int)Math.Ceiling(g.MeasureString(text,font).Width)+D(16));
        }
        Art.Fill(g,hint,D(4),Color.FromArgb(128,24,28,31));
        Art.Label(g,text,hint,D(13),scrollError==null?Color.White:Color.FromArgb(255,220,164));
        DrawToolbar(g);
    }
}
}
