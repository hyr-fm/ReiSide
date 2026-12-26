using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Render composite frames from the two published binaries, including the real
// Border + TextBlock and recorded desktop origin. A crop only strips completely
// transparent outer rows and columns. No interpolation between capture times.
internal static partial class Probe {
    const string capture="capture";
    static SHA256 sha;
    static long bytes;
    static Dictionary<string,int> seenImage;
    static List<int[]> pictures;
    static string folder;
    // WPF releases native render surfaces on the dispatcher. A long
    // synchronous export can outrun that queue. Reuse one cleared surface
    // per size, and detach each saved crop from it before painting again.
    static RenderTargetBitmap surface;
    static byte[] data;
    static int freshChecks,serial;
    static int Index(Visual visual,int w,int h,int scale){
        if(surface==null||surface.PixelWidth!=w*scale||surface.PixelHeight!=h*scale){
            surface=new RenderTargetBitmap(w*scale,h*scale,96*scale,96*scale,PixelFormats.Pbgra32);
            data=new byte[w*h*scale*scale*4];
        }
        var pic=surface;
        pic.Clear();pic.Render(visual);
        pic.CopyPixels(data,pic.PixelWidth*4,0);
        var key=Convert.ToBase64String(sha.ComputeHash(data));
        // Compare every sample of the first complete look, and spot-check
        // the rest, against a new empty surface at the same animation time.
        if(serial++<973||serial%43==0){
            var other=Render(visual,w,h,scale);
            Check(key==Convert.ToBase64String(sha.ComputeHash(Pixels(other))),"stale pixels on recording surface");
            freshChecks++;
        }
        int row;
        if(seenImage.TryGetValue(key,out row))return row;
        int left=pic.PixelWidth,top=pic.PixelHeight,right=-1,bottom=-1;
        for(int y=0,p=3;y<pic.PixelHeight;y++)
        for(int x=0;x<pic.PixelWidth;x++,p+=4){
            if(data[p]==0)continue;
            left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
        }
        Check(left>0&&top>0&&right<pic.PixelWidth-1&&bottom<pic.PixelHeight-1&&right>left,"clipped capture");
        int width=right-left+1,height=bottom-top+1;
        var region=new Int32Rect(left,top,width,height);
        var pixels=new byte[width*height*4];
        pic.CopyPixels(region,pixels,width*4,0);
        var crop=BitmapSource.Create(width,height,pic.DpiX,pic.DpiY,PixelFormats.Pbgra32,null,pixels,width*4);
        row=pictures.Count;
        var name=Path.Combine(folder,row+".png");
        Save(crop,name);
        bytes+=new FileInfo(name).Length;
        pictures.Add(new[]{left,top,width,height,scale});
        seenImage.Add(key,row);
        return row;
    }
    static object[] Snap(int id,int n){
        Check(pet.Width==166&&pet.Height==282,"unexpected size");
        bool talking=bubble.Visibility==Visibility.Visible;
        int shot=Index(root,166,282,2);
        double y=talking?Math.Round(TextTop(),3):-1;
        return new object[]{shot,(int)desktopX,Activity(),y};
    }
    static List<object[]> Trip(int id,bool interrupted){
        var film=new List<object[]>();
        Prepare(id,interrupted);
        int begin=baseline?28:15;
        int total=interrupted?147:505;
        double firstY=-1;
        for(int n=0;n<total;n++){
            if(!interrupted&&n==70)Call(life,"Reply","安心一点了吗？我还在。");
            if(interrupted&&n==76)Call(pet,"Do","settle");
            if(n==begin)Depart();else Pulse();
            if(n==29)Check(Read<double>(route,"time")>0 && Read<double>(route,"time")<.04,"unmatched route starts");
            if(interrupted&&n<30)continue;
            var a=Snap(id,n);
            if((double)a[3]>0){
                if(firstY<0)firstY=(double)a[3];
                if(!baseline)Check(Math.Abs(firstY-(double)a[3])<.001,"speech shifted");
            }
            film.Add(a);
        }
        Check(firstY>0,"no caption");
        Check(Activity()==(interrupted?"desk":"read"),"missing end pose");
        if(!interrupted)Check(Read<bool>(route,"Complete")&&Math.Abs(desktopX-192)<.1,"did not arrive");
        return film;
    }
    static List<object[]> Reading(int id){
        var rows=new List<object[]>();
        Prepare(id,false);Call(life,"Act","read");
        Set(actor,"Pose","read");Set(actor,"Age",6.60);
        Set(pet,"seen",Read<int>(life,"Generation"));
        Pulse(0);
        Call(life,"Reply","雨停了，猫还在檐下。");
        for(int n=0;n<168;n++){
            Pulse();
            Check(Activity()=="read"&&message.Text=="雨停了，猫还在檐下。","lost reading");
            rows.Add(Snap(id,n));
        }
        return rows;
    }
    static Dictionary<string,int> Album(int id){
        var poses=new Dictionary<string,int>();
        var body=(FrameworkElement)Make("Actor");
        Set(body,"Art",Read<object>(actor,"Art"));Set(body,"Age",1.0);
        foreach(string pose in new[]{"stand","walk","turn","aside","stretch","wave","desk","read","knees","drink","sleep","pillow"}){
            Set(body,"Pose",pose=="turn"?"walk":pose);
            Set(body,"Turn",pose=="turn"?.5:-1.0);Set(body,"StepsTaken",12.0);
            body.Measure(new Size(128,212));body.Arrange(new Rect(0,0,128,212));
            body.InvalidateVisual();body.UpdateLayout();
            poses.Add(pose,Index(body,128,212,3));
        }
        return poses;
    }
    static void Run(){
        Directory.CreateDirectory(capture);
        sha=SHA256.Create();
        string digest;
        using(var file=File.OpenRead(inputPath))digest=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
        var json=new JavaScriptSerializer{MaxJsonLength=20000000};
        File.WriteAllText(Path.Combine(capture,"build.json"),json.Serialize(new{version=assembly.GetName().Version.ToString(),sha256=digest}));
        foreach(int id in Appearances()){
            folder=Path.Combine(capture,id.ToString());Directory.CreateDirectory(folder);
            pictures=new List<int[]>();seenImage=new Dictionary<string,int>();bytes=0;
            var trip=Trip(id,false);
            var stop=Trip(id,true);
            var read=Reading(id);
            var floor=new List<object[]>();
            FloorRoute(id,false,n=>floor.Add(Snap(id,n)));
            var album=Album(id);
            var index=new{id,pictures,trip,stop,read,floor,album};
            File.WriteAllText(Path.Combine(folder,"index.json"),json.Serialize(index),new UTF8Encoding(false));
            Console.WriteLine("Look {0}, {1} frames, {2} album views, {3} cropped PNGs, {4:F1} MiB",id,trip.Count+stop.Count+read.Count+floor.Count,album.Count,pictures.Count,bytes/1048576.0);
        }
        Console.WriteLine("Fresh render comparisons {0}, mismatches 0",freshChecks);
        sha.Dispose();
    }
}
