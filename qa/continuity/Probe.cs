using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Load a published binary, never its entry point. The test constructor cannot
// create a tray icon, read settings or open a user's chat profile.
internal static partial class Probe
{
    const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
    static Assembly assembly;
    static string inputPath,previousPath;
    static Window pet,frozen;
    static object life;
    static FrameworkElement actor,root;
    static Border bubble;
    static TextBlock message;
    static bool baseline;
    static int[] Appearances(){
        var field=assembly.GetType("Wardrobe").GetField("AppearanceIds");
        return field==null?new[]{0,1,2,3,4,5}:(int[])field.GetValue(null);
    }
    static Dictionary<string,string[]> TapLines(){
        var field=assembly.GetType("Life").GetField("tapLines",BindingFlags.Static|BindingFlags.NonPublic);
        return (Dictionary<string,string[]>)field.GetValue(null);
    }
    static bool HasChibi {get{return Array.IndexOf(Appearances(),23)>=0;}}
    static T Read<T>(object o,string k) {
        var t=o.GetType();
        var f=t.GetField(k,flags);
        return (T)(f==null?t.GetProperty(k,flags).GetValue(o,null):f.GetValue(o));
    }
    static void Set(object o,string k,object value){
        var t=o.GetType();
        var field=t.GetField(k,flags);
        if(field!=null){field.SetValue(o,value);return;}
        var prop=t.GetProperty(k,flags);
        if(prop==null)throw new MissingMemberException(t.Name,k);
        prop.SetValue(o,value,null);
    }
    static bool Has(object o,string k){return o.GetType().GetField(k,flags)!=null;}
    static object Call(object o,string k,params object[] a){return o.GetType().GetMethod(k,flags).Invoke(o,a);}
    static object Make(string name,params object[] a){return Activator.CreateInstance(assembly.GetType(name,true),a);}
    static void Video(object o,string signal,double now){
        Call(o,"ObserveVideo",Enum.Parse(assembly.GetType("VideoSignal",true),signal),now);
    }
    static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    static void Init(Dictionary<string,string> settings=null){
        pet=(Window)(settings==null?Make("Pet",true):Make("Pet",true,settings));
        frozen=(Window)Make("Options",new Dictionary<string,string>());
        actor=Read<FrameworkElement>(pet,"actor");root=(FrameworkElement)pet.Content;
        bubble=Read<Border>(pet,"bubble");message=Read<TextBlock>(pet,"message");
        life=Read<object>(pet,"life");
        Check(Read<bool>(pet,"testing")&&Read<object>(pet,"store")==null,"test isolation");
        Set(pet,"checkScreen",double.MaxValue);
        pet.Left=-100000;pet.Top=-100000;
    }
    // Landmarks identify the rendered pixel under test, never the response.
    static void CheckLandmark(Point point,string label){
        string pose=Read<string>(life,"Pose");
        int before=Read<int>(life,"BubbleVersion");
        Call(pet,"BeginPress",point);
        Check(Read<int>(life,"BubbleVersion")==before,label+" responded on press");
        Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);
        Call(pet,"Service",.30,false); // One independent tap on a stopped clock.
        Check(Read<string>(life,"Pose")==pose&&Read<int>(life,"BubbleVersion")==before+1&&
            message.Text!=""&&message.Text==Read<string>(life,"Bubble"),label+" no single-tap reply");
        // Each landmark is independent of the previous one.
        Call(pet,"CancelReaction");Call(pet,"ResetTouches");
        Call(life,"ClearBubble");Call(pet,"DisplaySpeech","");
    }
    static void Layout(){
        var size=new Size(pet.Width,pet.Height);
        root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
    }
    static void Paint(double time){
        Set(pet,"phase",time);Set(pet,"lastPaint",-99.0);
        Set(pet,"dialog",frozen);
        try {Call(pet,"Tick",null,EventArgs.Empty);}
        finally {Set(pet,"dialog",null);}
        Set(actor,"CanTouch",false);
        actor.InvalidateVisual(); Layout();
        Check(!pet.IsVisible && new WindowInteropHelper(pet).Handle==IntPtr.Zero,"unexpected window");
    }
    static RenderTargetBitmap Render(Visual element,double w,double h,double scale=1){
        var pic=new RenderTargetBitmap((int)Math.Ceiling(w*scale),(int)Math.Ceiling(h*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        pic.Render(element);return pic;
    }
    static void Save(BitmapSource img,string name){
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));
        using(var s=File.Create(name))png.Save(s);
    }
    static byte[] Pixels(BitmapSource bmp){
        byte[] bytes=new byte[bmp.PixelWidth*bmp.PixelHeight*4];
        bmp.CopyPixels(bytes,bmp.PixelWidth*4,0);return bytes;
    }
    [STAThread] static int Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        try{
#if PRACTICE
            args=new[]{Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"绫波丽桌宠.exe"),"preview"};
#endif
            inputPath=args[0];
            previousPath=args.Length>2?args[2]:"";
            assembly=Assembly.Load(File.ReadAllBytes(inputPath));
            baseline=args[1]=="baseline";
            Console.WriteLine("Assembly "+assembly.GetName().Version+" | "+args[1]);
            Run();
            return 0;
        }catch(Exception e){
            for(var cause=e;cause!=null;cause=cause.InnerException){
                Console.WriteLine(cause.GetType().Name+" | "+cause.Message);
                try{Console.WriteLine(cause.StackTrace);}catch{ }
            }
            return 1;
        }
        finally {app.Shutdown();}
    }
}
