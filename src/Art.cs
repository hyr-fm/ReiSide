using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed class Frame
{
    public BitmapSource Image;
    public Rect Source;
    public double Height, Width;
    public double Pivot;
    public Rect Ink=new Rect(0,0,1,1);
    public Frame(BitmapSource bitmap,Int32Rect box,double height,int packedX=-1)
    {
        // Eye, blink and page overlays use the original sheet coordinates.
        Source = new Rect(box.X,box.Y,box.Width,box.Height);
        if(packedX>=0)box=new Int32Rect(packedX,0,box.Width,box.Height);
        var crop = new CroppedBitmap(bitmap,box);
        crop.Freeze();
        Image=crop;
        Height=height;
        Width=height*box.Width/box.Height;
    }
    // Anchor the axis of the skull, never the changing extent of an arm, shoe or scarf.
    // Read just the upper slice of the silhouette once per frame when loading a costume.
    internal static void Align(Frame frame)
    {
        var bitmap = new FormatConvertedBitmap(frame.Image, PixelFormats.Bgra32, null, 0);
        int w = bitmap.PixelWidth, y = bitmap.PixelHeight * 4 / 100;
        int rows = Math.Max(1, bitmap.PixelHeight * 11 / 100);
        byte[] pixels = new byte[w * rows * 4];
        bitmap.CopyPixels(new System.Windows.Int32Rect(0, y, w, rows), pixels, w * 4, 0);
        int count = 0;
        double sum = 0;
        for (int row = 0, p = 3; row < rows; row++)
            for (int x = 0; x < w; x++, p += 4)
                if (pixels[p] >= 128) { sum += x + .5; count++; }
        if (count != 0) frame.Pivot = (.5 - sum / (count * (double)w)) * frame.Width;
    }
    public void AlignFeet(){
        var image=new FormatConvertedBitmap(Image,PixelFormats.Bgra32,null,0);
        int w=image.PixelWidth,h=image.PixelHeight,rows=Math.Max(1,h/14);
        byte[] p=new byte[w*rows*4];
        image.CopyPixels(new Int32Rect(0,h-rows,w,rows),p,w*4,0);
        double sum=0;int n=0;
        for(int i=3;i<p.Length;i+=4)if(p[i]>127){sum+=((i/4)%w)+.5;n++;}
        if(n>0)Pivot=(.5-sum/(w*n))*Width;
    }
    public void MatchStandingDensity(){
        // Both coat portraits are supplied at roughly twice the density of
        // the pose sheets. Filter once before WPF scales to the screen. Keep
        // the source rectangle unchanged for the high-resolution eye masks.
        if(Image.PixelHeight>=Height*8){
            var filtered=new TransformedBitmap(Image,new ScaleTransform(.5,.5));
            filtered.Freeze();Image=filtered;
        }
        // The two coat portraits have padded, hand-calibrated crops. Keep
        // the original eye coordinates and measure their visible part once.
        var bounds=SheetData.Measure("coat-ink",Image,1)[0];
        double w=Image.PixelWidth,h=Image.PixelHeight;
        Ink=new Rect(bounds.X/w,bounds.Y/h,bounds.Width/w,bounds.Height/h);
    }
}

internal sealed partial class Wardrobe
{
    public readonly Frame[] Still;
    Frame[] actions,sitting,floor;
    readonly Frame[][] reactions=new Frame[3][];
    static Frame[] Set(string name,params double[] heights){
        var a=new Frame[heights.Length];Sheet(name,a,heights);return a;
    }
    public Frame[] Action{get{return actions??(actions=Set("action"+Id,110,205,143,143));}}
    public Frame[] Sit{get{
        if(sitting==null){
            sitting=Set(Id==0?"sit0":"feel"+Id+"3",180,164,147,147);
            // The stool is the same width in all four panels. Register its
            // outside leg to the first standing pose, not the changing box
            // of the torso and hair as she leans forward.
            Frame.Align(sitting[0]);
            double stool=sitting[0].Pivot+sitting[0].Width*.5;
            foreach(Frame f in sitting)f.Pivot=stool-f.Width*.5;
        }
        return sitting;
    }}
    public Frame[] Floor{get{
        if(floor==null){
            floor=new Frame[5];
            Sheet("floor"+Id,floor,new double[]{180,164,147,129,111});
            // A short forward lean followed by weight shifting back onto
            // the floor. Register on the skull, never the widening skirt.
            // The school uniform's standing head is 5.5 DIP left of centre.
            // Split that shift across the first bend instead of snapping upright.
            double[] lean={Id==0?-3:0,-4,-4,-1,2.5};
            for(int i=0;i<floor.Length;i++){
                Frame.Align(floor[i]);
                floor[i].Pivot+=lean[i];
            }
        }
        return floor;
    }}
    public Frame React(int n){
        int k=n/4;
        double h=k==1?180:143;
        if(reactions[k]==null)reactions[k]=Set("feel"+Id+k,h,h,h,h);
        return reactions[k][n%4];
    }
    Frame[] tilt;
    Frame[] aside;
    public Frame Aside(double age){
        if(aside==null){
            aside=new Frame[4];
            Sheet("aside"+Id,aside,new double[]{180,180,180,179});
            foreach(Frame f in aside)f.AlignFeet();
        }
        // Small head turn, with a follow-through at the shoulders, then a downward glance.
        return aside[age<.13?0:age<.31?1:age<.57?2:age<2.65?3:age<3.35?2:age<3.7?1:0];
    }
    public Frame Tilt(double age){
        if(tilt==null){
            tilt=new Frame[4];
            Sheet("tilt"+Id,tilt,new double[]{143,142,141,141});
            foreach(Frame f in tilt)f.AlignFeet();
        }
        // Her head reaches its angle first. The ends of her bob settle an instant later.
        return tilt[age<.12?0:age<.25?1:age<.43?2:age<3.50?3:age<3.65?2:age<3.81?1:0];
    }
    public static readonly string[] Responses={"look","tilt","smile","shy","hair","wave","offer","hand","drawing","flowers","listen","yawn"};
    static Frame[] night;
    public static Frame Pillow(double age){
        if(night==null){
            night=new Frame[4];
            Sheet("night",night,new double[]{111,111,102,101});
        }
        double t=age%19;
        return night[t<4?0:t<5.5?1:t<9?2:3];
    }
    // Appearance keys are persisted in profiles and also identify their own atlases.
    public const int McEva=22;
    public static readonly int[] OutfitIds={0,1,2,3,4,RadioFila,McEva,Chibi};
    public static readonly int[] AppearanceIds={0,1,2,3,4,5,RadioFila,McEva,Chibi};
    public readonly int Id;
    public const int RadioFila=6;
    public static readonly string[] Names={"蓝白校服","白色驾驶服","针织衫与绿裙","深色大衣与围巾","牛角扣大衣 · 戴帽","牛角扣大衣 · 放下帽子","蓝白外套与条纹长裙"};
    public static string NameOf(int id){return id==McEva?"米色风衣与长靴":id==Chibi?"Q 版校服":Names[id];}
    public static readonly string[] Basic={"stand","desk","knees","read"};
    public static readonly string[] Events={"sleep","stretch","drink","eat"};

    internal static BitmapSource Read(string name)
    {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".png")){
            if(stream==null) throw new FileNotFoundException(name);
            var b=new BitmapImage();
            b.BeginInit(); b.CacheOption=BitmapCacheOption.OnLoad; b.StreamSource=stream; b.EndInit();
            b.Freeze(); return b;
        }
    }
    public static void Sheet(string name,Frame[] output,double[] heights)
    {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".sheet")){
            Int32Rect[] boxes;
            BitmapSource bitmap;
            if(stream==null){
                bitmap=Read(name);
                boxes=SheetData.Measure(name,bitmap,output.Length);
            }else{
                boxes=new Int32Rect[output.Length];
                bitmap=SheetData.Decode(stream,boxes);
            }
            int x=0;
            for(int i=0;i<boxes.Length;i++){
                var box=boxes[i];
                // Zero-height slots are replaced by a different sheet below.
                if(heights[i]>0){
                    if(box.IsEmpty)throw new InvalidDataException(name+" missing frame "+i);
                    output[i]=new Frame(bitmap,box,heights[i],stream==null?-1:x);
                }
                x+=box.Width;
            }
        }
    }
    static string BaseSheet(int id){return id==0?"poses":id==1?"pilot":"base"+id;}
    static Frame Coat(int id){
        Frame frame=Set(id==4?"winter":"duffle",180)[0];
        frame.MatchStandingDensity();
        return frame;
    }
    internal static BitmapSource Preview(int id){
        if(id==4||id==5)return Coat(id).Image;
        if(id==Chibi)return Set("q23Base",180,165,143,168)[0].Image;
        return Set(BaseSheet(id),180,0,0,0)[0].Image;
    }
    public Wardrobe(int id)
    {
        Id=id;
        if(id==Chibi){Still=Set("q23Base",180,165,143,168);LoadChibi();return;}
        bool coat=id==4||id==5,desk=id==RadioFila||id==McEva;
        Still=Set(BaseSheet(id),coat?0:180,desk?124:0,90,143);
        if(!desk)Still[1]=Set("dream"+Id,0,0,0,124)[3];
        if(coat)Still[0]=Coat(id);
    }
}

internal sealed class Actor : FrameworkElement
{
    public Wardrobe Art;
    public string Pose="desk";
    public double Time,Age,Blink,LookX,LookY,Zoom=1;
    public double PaintedLids=double.NaN;
    public double LidAmount {get{return DeskLids.Amount(Age,Blink);}}
    public bool FixedDesk {get{return Pose=="desk"&&Transition<0;}}
    public bool FaceRight;
    // Target and its orientation describe the same painted frame until the next render.
    public bool Mirrored {get;private set;}
    public double HeartUntil;
    public double GestureRemaining=double.PositiveInfinity,GestureHeight;
    public double PageStart=double.NegativeInfinity;
    public double PageTime{get{return Time-PageStart<12?Time-PageStart:(Age+14)%21;}}
    public Rect Target;
    public double Ground, HeadY;
    public int Previous=1, Transition=-1;
    public bool Rising,FloorSeat;
    public int SeatStages=4;
    public double SeatRate {get{return FloorSeat?8.75:7;}}
    public bool CanTouch;
    static readonly Brush Rose=new SolidColorBrush(Color.FromRgb(207,100,116));
    public Actor(){RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);}
    // Use this pose's drawing even before WPF has arranged the next frame.
    // HeadY is a result of painting and can still describe the previous pose.
    Frame Drawing(out int pose)
    {
        pose=Array.IndexOf(Wardrobe.Basic,Pose);
        int action=Array.IndexOf(Wardrobe.Events,Pose);
        int feeling=Array.IndexOf(Wardrobe.Responses,Pose);
        Frame f;
        if(Transition>=0) { f=(FloorSeat?Art.Floor:Art.Sit)[Transition]; pose=-1; }
        else if(Pose=="aside"){f=Art.Aside(GestureRemaining<.42?4-GestureRemaining*3.2:Age);pose=-1;}
        else if(Pose=="desk")f=Art.Still[1];
        else if(Pose=="heart")f=Art.React(2); // Q makes a heart with both hands.
        else if(Pose=="pillow")f=Art.Id==Wardrobe.Chibi?Art.ChibiPillow(Age):Wardrobe.Pillow(Age);
        else if(feeling>=0){
            if(Pose=="listen"&&(Age<.22||GestureRemaining<.18))f=Art.Still[3];
            else if(Pose=="wave"&&Art.Id==Wardrobe.Chibi)f=Art.ChibiWave(Age);
            else if(Pose=="wave"&&Age<.25)f=Art.React(4);
            else if(Pose=="shy"&&Age<.22)f=Art.React(2);
            else if(Pose=="tilt")f=Art.Tilt(GestureRemaining<.4?4-GestureRemaining*1.25:Age);
            else f=Art.React(feeling);
        }
        else if(action>=0) f=Art.Action[action];
        else { if(pose<0)pose=Previous; f=Art.Still[pose]; }
        return f;
    }
    internal const double TallestPose=205,HandHeight=194;
    internal double SpeechClearance {
        get {
            // Heights above the floor, excluding the window's 3-DIP inset.
            // Include the entire action, not the bob of a single frame.
            if(Pose=="stretch")return TallestPose;
            if(GestureHeight>0)return GestureHeight;
            if(Pose=="hand"&&Time<HeartUntil)return HandHeight;
            if(Pose=="heart")return 184;
            if(Transition>=0||Pose=="aside")return 180;
            if(Art.Id==Wardrobe.Chibi){
                if(Pose=="pillow")return Wardrobe.ChibiRestHeight+21;
                int index;
                return Drawing(out index).Height+(Pose=="sleep"?21:0);
            }
            if(Pose=="sleep")return 110+21;
            if(Pose=="pillow")return 111+21;
            if(Pose=="tilt")return 143;
            int pose;
            return Drawing(out pose).Height;
        }
    }
    // Both drawing and screen placement use the current frame's actual
    // pivot and orientation, including when a reaction changes the art.
    // The Q turn starts on its own standing frame. Flipping that frame
    // independently swaps the toy between hands at both ends of the turn.
    bool Mirror {get{return Pose=="aside"&&Transition<0&&Art.Id!=Wardrobe.Chibi?!FaceRight:FaceRight;}}
    Rect FrameBox(Frame f,double center,double ground,double rise)
    {
        double h=f.Height*Zoom+rise,w=f.Width*Zoom;
        return new Rect(center-w/2+f.Pivot*Zoom,ground-h,w,h);
    }
    internal Rect BodyBounds(double width,double height)
    {
        int pose;
        Frame f=Drawing(out pose);
        // Reserve the top of a breath without moving the window every frame.
        Rect r=FrameBox(f,width*.5,height-3*Zoom,FixedDesk?0:Zoom*.55);
        r=new Rect(r.X+f.Ink.X*r.Width,r.Y+f.Ink.Y*r.Height,f.Ink.Width*r.Width,f.Ink.Height*r.Height);
        if(Mirror)r.X=width-r.Right;
        return r;
    }
    protected override void OnRender(DrawingContext dc)
    {
        if(Art==null)return;
        double z=Zoom;
        bool pat=Pose=="hand"&&Time<HeartUntil&&Transition<0;
        int pose;
        Frame f=Drawing(out pose);
        double wave=Math.Sin(Time*1.67), center=ActualWidth*.5, y=ActualHeight-3*z;
        Ground=y;
        double rise=FixedDesk?0:z*wave*.55;
        if(pat)rise-=Math.Pow(Math.Sin(Math.Min(Age,1.2)*Math.PI/1.2),2)*3*z;
        var dest=FrameBox(f,center,y,rise);
        bool mirror=Mirror;
        Mirrored=mirror;
        Target=mirror?new Rect(2*center-dest.Right,dest.Y,dest.Width,dest.Height):dest;HeadY=dest.Top;
        if(mirror)dc.PushTransform(new ScaleTransform(-1,1,center,y));
        // Let Windows route alpha-zero pixels to the desktop. A subtle
        // one-DIP outline keeps small features clickable.
        if(CanTouch){
            var hit=dest;hit.Inflate(1,1);
            dc.PushOpacity(2.0/255);dc.DrawImage(f.Image,hit);dc.Pop();
        }
        dc.DrawImage(f.Image,dest);
        PaintedLids=FixedDesk?LidAmount:double.NaN;
        if(FixedDesk&&Art.Id!=Wardrobe.Chibi)DeskLids.Draw(dc,Art.Id,f.Source,dest,PaintedLids);
        else if(pose>=0){
            if(Art.Id==Wardrobe.Chibi)
                ChibiEyes.Draw(dc,pose,f,dest,FixedDesk?PaintedLids:Blink,mirror?-LookX:LookX,LookY);
            else Eyes.Draw(dc,Art.Id,pose,f,dest,Blink,mirror?-LookX:LookX,LookY,pat);
            if(pose==3) BookPage.Draw(dc,Art.Id,f.Source,dest,PageTime);
        }
        if(pat||Pose=="heart"&&Transition<0){
            for(int i=0;i<3;i++){
                double a=(Age+i*.5)%1.5/1.5;
                dc.PushOpacity(Math.Sin(a*Math.PI)*.85);
                dc.PushTransform(new TranslateTransform(center+(18+i*4)*z,dest.Top+(12-a*22)*z));
                dc.PushTransform(new ScaleTransform(z*.62,z*.62));
                dc.DrawGeometry(Rose,null,Heart);dc.Pop();dc.Pop();dc.Pop();
            }
        }
        if(mirror)dc.Pop();
        if(Pose=="sleep"||Pose=="pillow"&&Age%19>=9){
            for(int i=0;i<2;i++){
                double a=(Time*.45+i*.5)%1;
                var text=new FormattedText("z",System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,new Typeface("Georgia"),(10+4*a)*z,Brushes.SlateGray,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.PushOpacity(.9*Math.Sin(a*Math.PI));
                double offset=(10+8*a)*z;
                dc.DrawText(text,new Point(mirror?Target.Right-offset-text.Width:Target.Left+offset,dest.Top-(a*20)*z));
                dc.Pop();
            }
        }
    }
    static readonly Geometry Heart=Geometry.Parse("M0,3 C-8,-4 -11,5 0,11 C11,5 8,-4 0,3 Z");
}
