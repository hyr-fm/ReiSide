using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Test the shipping executable without calling its entry point or creating a visible window.
internal static class Compare
{
    static int[] appearances={0,1,2,3,4,5};
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static FieldInfo Field(object o, string key) { return o.GetType().GetField(key, Any); }
    static T Get<T>(object o, string key) {
        var f = Field(o,key);
        return (T)(f!=null ? f.GetValue(o) : o.GetType().GetProperty(key, Any).GetValue(o, null));
    }
    static void Set(object o, string key, object value) { Field(o,key).SetValue(o, value); }
    static object Call(object o, string key, params object[] args) {
        return o.GetType().GetMethod(key,Any).Invoke(o,args);
    }
    static void Require(bool ok, string message) {
        if (!ok) throw new Exception(current+" "+message);
    }
    static Window pet, frozen;
    static FrameworkElement actor, root;
    static Border bubble;
    static TextBlock message;
    static object life;
    static string current;
    static int cases, actions, pageChecks, maxDelta, minTop=999, minHead=999, maxLines;
    static long pixels;
    static string[] modes={"desk","read","stand","nap","knees","pillow","drink","stretch","desk-blink","read-mid"};
    static StringBuilder report=new StringBuilder();
    static StreamWriter results;
    static Dictionary<int,DrawingVisual> sheets=new Dictionary<int,DrawingVisual>();
    static Dictionary<int,DrawingContext> paint=new Dictionary<int,DrawingContext>();

    static void Log(string line) { report.AppendLine(line);Console.WriteLine(line); }
    static void Layout() {
        var s=new Size(pet.Width,pet.Height);
        root.Measure(s);root.Arrange(new Rect(new Point(),s));root.UpdateLayout();
    }
    static RenderTargetBitmap Render(FrameworkElement el) {
        var b=new RenderTargetBitmap((int)Math.Ceiling(el.ActualWidth),(int)Math.Ceiling(el.ActualHeight),96,96,PixelFormats.Pbgra32);
        b.Render(el);
        return b;
    }
    static void SaveImage(BitmapSource b, string file) {
        var p=new PngBitmapEncoder();
        p.Frames.Add(BitmapFrame.Create(b));
        using(var f=File.Create(file))p.Save(f);
    }
    static byte[] Pixels(BitmapSource b) {
        byte[] data=new byte[b.PixelWidth*b.PixelHeight*4];b.CopyPixels(data,b.PixelWidth*4,0);return data;
    }
    static int Delta(byte[] a,byte[] b) {
        Require(a.Length==b.Length,"frame changed size");
        int delta=0;
        for(int i=0;i<a.Length;i+=4)if(a[i]!=b[i]||a[i+1]!=b[i+1]||a[i+2]!=b[i+2]||a[i+3]!=b[i+3])delta++;
        return delta;
    }
    static void Paint() {
        // The test window has no HWND, is never shown and never starts its stopwatch.
        // A never-shown options instance uses the ordinary simulation pause branch only
        // while rendering. Real input is serviced BEFORE this guard is attached.
        Set(pet,"dialog",frozen);Set(pet,"lastPaint",-50.0);
        try { Call(pet,"Tick",null,EventArgs.Empty); }
        finally { Set(pet,"dialog",null); }
        // Exclude the intentionally invisible hit-test layer only. Leave all real art,
        // expression, eye, page, reaction and accessory fields exactly as Tick set them.
        Set(actor,"CanTouch",false);
        actor.InvalidateVisual();
        Layout();
        Require(!pet.IsVisible&&new WindowInteropHelper(pet).Handle==IntPtr.Zero,"unexpected UI");
    }
    static string Act(string mode) {
        if(mode=="desk-blink")return "desk";
        if(mode=="read-mid")return "read";
        return mode;
    }
    static void Start(string mode,int size) {
        Call(life,"ResetBond");
        Call(life,"Act","auto");
        Call(pet,"Do",Act(mode));
        Call(life,"ClearBubble");
        string pose=Get<string>(life,"Pose");
        Require(pose==(mode=="nap"?"sleep":Act(mode)),"pose "+pose);
        Set(pet,"seen",Get<int>(life,"Generation")); Set(pet,"phase",7.25);
        Set(pet,"blinkAt",mode=="desk-blink"?7.15:11.0);
        Set(actor,"Pose",pose);Set(actor,"Transition",-1);Set(actor,"Age",mode=="read"?7.61:3.45);
        Set(actor,"PageStart",mode=="read-mid"?6.87:double.NegativeInfinity);
        Set(actor,"HeartUntil",0.0);Set(actor,"LookX",0.0);Set(actor,"LookY",0.0);
        Call(pet,"Apply",size);
        Paint();
    }
    static Point Locate(byte[] data,int width, string zone) {
        var target=Get<Rect>(actor,"Target");
        // Pick an actual opaque pixel in the requested zone, as near the region's center as possible.
        double ty=zone=="head"?.10:zone=="feet"?.84:zone=="cup"?.31:.40;
        Point expected=new Point(target.Left+target.Width*.5,target.Top+target.Height*ty);
        for(int radius=0;radius<Math.Max(target.Width,target.Height);radius++){
            for(int y=-radius;y<=radius;y++)for(int x=-radius;x<=radius;x++){
                if(Math.Abs(y)!=radius&&Math.Abs(x)!=radius)continue;
                int px=(int)Math.Floor(expected.X)+x,py=(int)Math.Floor(expected.Y)+y;
                if(px<0||py<0||px>=width||py>=data.Length/(width*4))continue;
                var p=new Point(px+.5,py+.5);
                if(!target.Contains(p)||data[(py*width+px)*4+3]<200)continue;
                return p;
            }
        }
        throw new Exception(current+" no click pixel for "+zone);
    }
    static void Tap(Point p) {
        int stamp=Get<int>(life,"BubbleVersion");
        string old=Get<string>(life,"Bubble");
        Call(pet,"BeginPress",p);
        Require(Get<int>(life,"BubbleVersion")==stamp,"reply before release");
        Call(pet,"UpdatePress",Get<Point>(pet,"initial"),false);
        Call(pet,"Service",.30,false); // Independent single on the stopped clock.
        Require(Get<int>(life,"BubbleVersion")==stamp+1&&Get<string>(life,"Bubble")!=old&&
            Get<TextBlock>(pet,"message").Text==Get<string>(life,"Bubble"),"single tap did not change the text");
    }
    static void Photo(int id,int size,int row) {
        var img=Render(root);
        int w=img.PixelWidth,h=img.PixelHeight;
        int x=Array.IndexOf(appearances,id)*w,y=row*h;
        DrawingContext d=paint[size];
        d.DrawRectangle((row+id)%2==0?Brushes.AliceBlue:new SolidColorBrush(Color.FromRgb(34,47,64)),null,new Rect(x,y,w,h));
        d.DrawImage(img,new Rect(x,y,w,h));
    }
    static void Scene(int id,int size,int index) {
        string mode=modes[index];
        // Retire the previous WPF composition batch before allocating more render targets.
        pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
        current=id+" / "+size+" / "+mode;
        Start(mode,size);
        var baseImg=Render(actor);
        var before=Pixels(baseImg);
        var bounds=Get<Rect>(actor,"Target");
        Require(bounds.Left>=0&&bounds.Top>=0&&bounds.Right<=pet.Width+.01&&bounds.Bottom<=pet.Height+.01,"crop "+bounds);
        string pose=Get<string>(life,"Pose");
        int gen=Get<int>(life,"Generation");
        double age=Get<double>(actor,"Age"), time=Get<double>(actor,"Time"),page=Get<double>(actor,"PageTime");
        int pagePixels=0;
        if(pose=="read"){
            Require(page>0&&page<1.22,"page not turning");
            double old=Get<double>(actor,"PageStart");
            Set(actor,"PageStart",time-2);actor.InvalidateVisual();Layout();
            pagePixels=Delta(before,Pixels(Render(actor)));
            Require(pagePixels>0,"page test control shows zero pixels");
            Set(actor,"PageStart",old);actor.InvalidateVisual();Layout();
            Require(Delta(before,Pixels(Render(actor)))==0,"page test control not restored");
            pageChecks++;
        }
        Point head=Locate(before,baseImg.PixelWidth,"head");
        int first=Get<int>(life,"BubbleVersion");
        int n=(pose=="read"||pose=="drink")?12:11;
        for(int i=0;i<n;i++){
            string tag;
            // The first seven presses form one burst on this frozen clock.
            // The remaining checks start from independent, settled inputs.
            if(i>=7)Call(pet,"ResetTouches");
            if(i<7){tag="tap"+(i+1);Tap(head);}
            else if(i==7){tag="menu-pat";Call(pet,"Do","pat");}
            else if(i==10){
                tag="long-hold";
                Call(pet,"BeginPress",Locate(before,baseImg.PixelWidth,"middle"));
                int stamp=Get<int>(life,"BubbleVersion");
                Call(pet,"Service",.72,true);
                Require(Get<bool>(pet,"longPress")&&Get<int>(life,"BubbleVersion")==stamp,"early hold response");
                Call(pet,"UpdatePress",Get<Point>(pet,"initial"),false);
                Require(Get<int>(life,"BubbleVersion")==stamp+1,"hold must reply once at release");
            }else{
                tag=i==8?"middle":i==9?"feet":pose=="read"?"book":"cup";
                Tap(Locate(before,baseImg.PixelWidth,tag));
            }
            string words=Get<string>(life,"Bubble");
            Require(!string.IsNullOrEmpty(words),"missing reply "+tag);
            Require(!words.Contains("。"),"unexpected full stop "+words);
            if(i<7)Require(Get<int>(life,"BubbleVersion")==first+1+i,"missing follow-up line");
            Paint();
            string expected=pose;
            if(i==7&&pose=="stand")expected="hair";
            else if(i==0||i>=8){
                if(pose=="read")expected="listen";
                if(pose=="drink")expected="offer";
                if(pose=="stand")expected=i==10?"hand":"aside";
            }
            Require(Get<string>(actor,"Pose")==expected,tag+" unexpected response "+Get<string>(actor,"Pose"));
            Require(Get<string>(life,"Pose")==pose,tag+" lost the underlying pose");
            if(expected!=pose){Call(pet,"AdvanceReaction",2.1);Paint();}
            var after=Render(actor);
            int changed=Delta(before,Pixels(after));
            if(changed>0){
                SaveImage(baseImg,"changed-before.png");
                SaveImage(after,"changed-after.png");
            }
            maxDelta=Math.Max(maxDelta,changed);pixels+=before.Length/4;actions++;
            Require(changed==0,tag+" changed "+changed+" pixels");
            Require(Get<string>(life,"Pose")==pose&&Get<int>(life,"Generation")==gen&&Get<string>(actor,"Pose")==pose,tag+" pose changed");
            Require(Get<double>(actor,"Age")==age&&Get<double>(actor,"Time")==time&&Get<double>(actor,"PageTime")==page,tag+" timing changed");
            Require(Get<Rect>(actor,"Target")==bounds,tag+" moved");
            Require(bubble.Visibility==Visibility.Visible&&message.Text==words,tag+" bubble not displayed");
            var b=bubble.TransformToAncestor(root).TransformBounds(new Rect(bubble.RenderSize));
            double gap=bounds.Top-b.Bottom;
            minHead=Math.Min(minHead,(int)Math.Floor(gap+.00001));minTop=Math.Min(minTop,(int)Math.Floor(b.Top+.00001));
            maxLines=Math.Max(maxLines,(int)Math.Round(message.ActualHeight/16));
            Require(gap>=-.0001&&b.Top>=-.0001&&b.Left>=-.0001&&b.Right<=pet.Width+.0001&&b.Height>0,tag+" bubble position "+b+" actor "+bounds);
            Require(message.ActualHeight+13<=b.Height+.001,tag+" clipped message");
            Require(Get<bool>(life,"Napping")== (mode=="nap"),tag+" nap changed");
            results.WriteLine("{0},{1},{2},{3},{4},{5},{6},{7:f2},{8:f2},{9:f2},{10:f2},{11}",id,size,mode,tag,changed,before.Length/4,pagePixels,b.Top,b.Bottom,bounds.Top,gap,words.Replace(",","，"));
            if(index<6&&paint.ContainsKey(size)&&i==6)Photo(id,size,index);
        }
        cases++;
    }
    static void MakeSheet(int scale) {
        var v=new DrawingVisual();sheets.Add(scale,v);paint.Add(scale,v.RenderOpen());
    }
    static void FinishSheet(int scale) {
        var s=sheets[scale];paint[scale].Close();
        int w=(int)Math.Ceiling(Math.Max(166.0,148*scale/100.0));
        int h=(int)Math.Ceiling(220*scale/100.0+62);
        var img=new RenderTargetBitmap(w*appearances.Length,h*6,96,96,PixelFormats.Pbgra32);img.Render(s);
        SaveImage(img,"bubble-"+scale+".png");
    }
    static void Overlay() {
        int[] sizes={40,100,140,250};
        int collisions=0, bodies=0, total=0;
        using(var file=new StreamWriter("overlap.csv",false,new UTF8Encoding(true))) {
            file.WriteLine("outfit,state,scale,age,max_alpha,above_head_pixels,body_pixels,gap");
            foreach(int id in appearances) {
                Call(pet,"Outfit",id);
                foreach(string mode in new[]{"nap","pillow"})foreach(int size in sizes) {
                    pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                    current=id+" "+mode+" "+size;
                    int peak=0,affected=0;
                    Start(mode,size);
                    Set(actor,"Age",mode=="nap"?0.0:10.0);
                    Paint();
                    var frame=Render(actor);
                    Call(pet,"Tap",false);
                    Paint();
                    actor.Opacity=0;
                    var onlyBubble=Pixels(Render(root));
                    actor.Opacity=1;
                    for(int i=0;i<20;i++) {
                        double age=(mode=="nap"?0:10)+i/12.0;
                        Set(actor,"Age",age);Paint();
                        byte[] data=Pixels(Render(actor));
                        Rect image=Get<Rect>(actor,"Target");
                        var speech=bubble.TransformToAncestor(root).TransformBounds(new Rect(bubble.RenderSize));
                        int upper=0,body=0,strongest=0;
                        for(int k=3;k<data.Length;k+=4){
                            if(data[k]<12||onlyBubble[k]<128)continue;
                            if(k/4/frame.PixelWidth<image.Top)upper++;
                            else body++;
                            strongest=Math.Max(strongest,(int)data[k]);
                        }
                        file.WriteLine("{0},{1},{2},{3:f3},{4},{5},{6},{7:f2}",id,mode,size,age,strongest,upper,body,image.Top-speech.Bottom);
                        if(upper>0){collisions++;affected++;}
                        if(body>0)bodies++;
                        total++;
                        if(upper>peak || i==4&&peak==0) {
                            peak=upper;
                            if(id==0&&size==250) {
                                SaveImage(Render(root),mode+"-with-bubble.png");
                                SaveImage(Render(actor),mode+"-actor.png");
                            }
                        }
                    }
                    if(id==0)Log(mode+" "+size+"% overlap frames "+affected+"/20, peak "+peak+" pixels above hair.");
                }
            }
        }
        Log("Rest overlay check "+total+" frames; above-head z intersections "+collisions+", body intersections "+bodies+".");
        Require(bodies==0,"speech overlaps character");
    }
    [STAThread] static int Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        try {
            var app=new Application();app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            var info=new FileInfo(args[0]);
            Log("Input "+info.Name+" | "+info.Length+" bytes | UTC "+info.LastWriteTimeUtc.ToString("s"));
            var a=Assembly.Load(File.ReadAllBytes(args[0]));
            var keys=a.GetType("Wardrobe").GetField("AppearanceIds");
            if(keys!=null)appearances=(int[])keys.GetValue(null);
            pet=(Window)Activator.CreateInstance(a.GetType("Pet"),new object[]{true});
            frozen=(Window)Activator.CreateInstance(a.GetType("Options"),new object[]{new Dictionary<string,string>()});
            actor=Get<FrameworkElement>(pet,"actor");root=(FrameworkElement)pet.Content;
            bubble=Get<Border>(pet,"bubble");message=Get<TextBlock>(pet,"message");life=Get<object>(pet,"life");
            Require(Get<bool>(pet,"testing")&&Get<object>(pet,"store")==null,"must be isolated");
            pet.Left=-100000;pet.Top=-100000;Set(pet,"checkScreen",double.MaxValue);
            if(args.Length>1&&args[1]=="overlay"){Overlay();return 0;}
            bool quick=args.Length>1&&args[1]=="quick";
            int[] sizes=quick?new[]{100}:new[]{100,40,140,250};
            MakeSheet(100);if(!quick)MakeSheet(40);
            using(results=new StreamWriter("pairs.csv",false,new UTF8Encoding(true))){
                results.WriteLine("costume,scale,state,input,changed_pixels,total_pixels,page_control_pixels,bubble_top,bubble_bottom,actor_top,gap,reply");
                foreach(int id in quick?new[]{0}:appearances){
                    Call(pet,"Outfit",id);
                    Require(Get<int>(Get<object>(actor,"Art"),"Id")==id,"outfit mismatch");
                    foreach(int size in sizes)for(int i=0;i<modes.Length;i++)Scene(id,size,i);
                    Log("Costume "+id+" passed, cumulative "+cases+" scenes, "+actions+" inputs.");
                }
            }
            FinishSheet(100);if(!quick)FinishSheet(40);
            Log("All "+actions+" comparisons passed across "+cases+" scenes; "+pixels+" pixels tested, maximum differing pixels "+maxDelta+".");
            Log("Page controls with visible moving paper "+pageChecks+"; smallest bubble gap "+minHead+" DIP, top margin "+minTop+" DIP, maximum estimated text rows "+maxLines+".");
            Log("Never shown; Pet(true), no HWND, no tray, no user data. The actor and speech overlay were tested separately at 96 DPI.");
            return 0;
        } catch(Exception ex){Log("FAIL "+current+" "+ex);return 1;}
        finally {File.WriteAllText("report.txt",report.ToString(),Encoding.UTF8);}
    }
}
