using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;

// Test the production window and renderer. Never move the system pointer,
// inject input, capture the desktop or load a user's profile.
internal static partial class Probe {
    const int McEva=22;
    static int drops,hits,pairs;
    static double worst;
    static bool Mirrored {get{return Read<bool>(actor,"Mirrored");}}
    static double Dpi {get{return VisualTreeHelper.GetDpi(pet).DpiScaleX;}}

    static void Drop(Screen screen,double fraction,bool right){
        var bounds=screen.Bounds;
        double x=(bounds.Left+bounds.Width*fraction)/Dpi-pet.Width/2;
        double y=(bounds.Top+bounds.Height*.5)/Dpi-pet.Height/2;
        bool old=Mirrored;
        int stamp=Read<int>(life,"Generation");
        string pose=Activity();
        var grab=new Point(pet.Width/2,pet.Height/2);
        Call(pet,"BeginPress",grab);
        var release=new Point(x+grab.X,y+grab.Y);
        Call(pet,"UpdatePress",release,true);
        pet.UpdateLayout();
        Check(Read<bool>(pet,"drag")&&Mirrored==old&&Read<bool>(actor,"FaceRight")==old,"flipped during drag");
        Call(pet,"UpdatePress",release,false);
        pet.UpdateLayout();
        Check(Screen.FromHandle(new WindowInteropHelper(pet).Handle).Bounds==bounds,"wrong monitor");
        Check(Mirrored==right,"drop facing at "+bounds+" fraction "+fraction);
        Check(Read<string>(life,"Pose")==pose&&Activity()==pose&&Read<int>(life,"Generation")==stamp,"changed pose");
        Check(!Read<bool>(pet,"pressed")&&!Read<bool>(pet,"drag"),"unfinished press");
        drops++;
    }
    static void NativeDrops(){
        foreach(int size in new[]{40,100,250})foreach(string pose in new[]{"desk","read","knees","stand"}){
            Call(pet,"Apply",size);
            Call(life,"Act",pose);
            Set(actor,"Pose",pose);Set(actor,"Transition",-1);
            actor.InvalidateVisual();pet.UpdateLayout();
            foreach(var screen in Screen.AllScreens){
                Drop(screen,.25,true);
                Drop(screen,.51,true);Drop(screen,.49,true);
                Drop(screen,.75,false);
                Drop(screen,.49,false);Drop(screen,.51,false);
            }
        }
        Console.WriteLine("Monitors {0}, drops {1}, WPF scale {2}",Screen.AllScreens.Length,drops,Dpi);
    }
    // Sample visible landmarks in the original crop, not just a bounding box.
    static void Hit(BitmapSource frame,bool flipped,string zone,double x,double y){
        var b=Read<Rect>(actor,"Target");
        var p=new Point(b.X+b.Width*(flipped?1-x:x),b.Y+b.Height*y);
        byte[] pixel=new byte[4];
        frame.CopyPixels(new Int32Rect((int)(p.X*frame.DpiX/96),(int)(p.Y*frame.DpiY/96),1,1),pixel,4,0);
        Check(pixel[3]>48,Activity()+" missing "+zone+" at "+x+","+y);
        CheckLandmark(p,zone);
        hits++;
    }
    static byte[] Sample(int id,string pose,bool flipped,double scale){
        Set(actor,"FaceRight",flipped);Set(actor,"Pose",pose);
        Set(actor,"LookX",flipped?.4:-.4);
        actor.InvalidateVisual();Layout();
        var frame=Render(actor,pet.Width,pet.Height,scale);
        Check(Mirrored==flipped,"incorrect static transform");
        if(id==23){
            Hit(frame,flipped,"head",.50,.18);
            switch(pose){
                case "desk":
                    Hit(frame,flipped,"hand",.36,.40);Hit(frame,flipped,"hand",.70,.40);
                    Hit(frame,flipped,"shoulder",.52,.46);break;
                case "read":
                    Hit(frame,flipped,"hand",.34,.58);Hit(frame,flipped,"hand",.70,.58);
                    Hit(frame,flipped,"book",.52,.55);break;
                case "knees":Hit(frame,flipped,"hand",.26,.72);break;
                case "look":Hit(frame,flipped,"hand",.50,.60);break;
                case "tilt":Hit(frame,flipped,"hand",.33,.42);break;
                default:Hit(frame,flipped,"hand",.51,.60);Hit(frame,flipped,"hand",.73,.55);break;
            }
            return Pixels(frame);
        }
        Hit(frame,flipped,"head",pose=="desk"?.32:pose=="knees"?.5:.43,.13);
        if(pose=="desk"){
            Hit(frame,flipped,"hand",id==McEva?.405:.34,.24);
            Hit(frame,flipped,"hand",.23,id==McEva?.40:.44);
            Hit(frame,flipped,"shoulder",.64,.285);
        }else if(pose=="read"){
            Hit(frame,flipped,"hand",.30,.37);Hit(frame,flipped,"hand",.70,.37);
            Hit(frame,flipped,"book",.50,.34);
        }else if(pose=="knees"){
            Hit(frame,flipped,"hand",id==1?.13:id==3?.18:.22,.625);
        }else if(pose=="look"||pose=="tilt"){
            Hit(frame,flipped,"hand",.50,.55);
        }else{
            double hand=id==0?.28:id==4?.32:.13;
            Hit(frame,flipped,"hand",hand,id==0||id==4?.176:.545);
            Hit(frame,flipped,"hand",id==0?.50:1-hand,id==4?.176:.545);
        }
        return Pixels(frame);
    }
    static void CheckArt(){
        Set(actor,"CanTouch",false);Set(actor,"Blink",.48);
        Set(actor,"Age",7.6);Set(actor,"Time",2.0);
        foreach(int id in Appearances()){
            Call(pet,"Outfit",id);
            Check(Read<int>(Read<object>(actor,"Art"),"Id")==id,"wrong outfit "+id);
            foreach(int size in new[]{40,100,250}){
                Call(pet,"Apply",size);
                double scale=size==40?1:size==100?1.5:2;
                int width=(int)(pet.Width*scale);
                foreach(string pose in new[]{"desk","read","knees","stand","look","tilt"}){
                    var a=Sample(id,pose,false,scale);
                    var b=Sample(id,pose,true,scale);
                    ComparePair(a,b,width,pose);
                }
            }
        }
    }
    static void ComparePair(byte[] a,byte[] b,int width,string pose){
        long error=0,weight=0;
        for(int i=0;i<a.Length;i+=4){
            int j=i+4*(width-1-2*(i/4%width));
            for(int k=0;k<4;k++){
                error+=Math.Abs(a[i+k]-b[j+k]);weight+=a[i+k];
            }
        }
        worst=Math.Max(worst,(double)error/weight);
        Check(worst<.02,"mirror mismatch "+pose+" "+worst);
        pairs++;
    }
    static void CheckMcEva(){
        Call(pet,"Outfit",McEva);Call(pet,"Apply",250);
        Set(actor,"Blink",0d);Set(actor,"Age",3d);Set(actor,"Time",0d);
        double w=pet.Width,h=pet.Height;
        var poses=new DrawingVisual();
        using(var still=poses.RenderOpen()){
            int col=0;
            foreach(string pose in new[]{"stand","desk","read","hand"}){
                Set(actor,"Pose",pose);Call(pet,"DisplaySpeech","");
                byte[] first=null;
                double top=-1;
                foreach(bool right in new[]{false,true}){
                    Set(actor,"FaceRight",right);Set(actor,"LookX",0d);
                    actor.InvalidateVisual();Call(pet,"DisplaySpeech","……我在这里。");Layout();
                    var frame=Render(actor,w,h);
                    var r=Read<Rect>(actor,"Target");
                    var caption=bubble.TransformToAncestor(root).TransformBounds(new Rect(bubble.RenderSize));
                    if(top<0)top=TextTop();
                    Check(Mirrored==right&&new Rect(0,0,w,h).Contains(r),"cropped or reversed "+pose);
                    Check(bubble.Visibility==Visibility.Visible&&caption.Top>=0&&caption.Bottom<r.Top&&
                        Math.Abs(TextTop()-top)<.01,"caption drift or overlap "+pose);
                    var cell=new Rect(col*w,right?h:0,w,h);
                    still.DrawRectangle(right?Brushes.DarkSlateGray:Brushes.AliceBlue,null,cell);
                    still.DrawImage(Render(root,w,h),cell);
                    if(!right)first=Pixels(frame);
                    else ComparePair(first,Pixels(frame),frame.PixelWidth,pose);
                }
                col++;
            }
        }
        Save(Render(poses,4*w,2*h),"mceva-poses.png");
        Call(pet,"DisplaySpeech","");
        Console.WriteLine("Reflected pairs {0}, visible landmarks {1}, largest relative pixel error {2:P3}",pairs,hits,worst);
    }
    static void Run(){
        Init();CheckArt();CheckMcEva();
        Set(actor,"Pose","desk");Set(actor,"FaceRight",false);
        Call(pet,"Apply",100);
        var cfg=Read<Dictionary<string,string>>(pet,"cfg");
        cfg["top"]="0";cfg["pass"]="1";cfg["full"]="0";
        cfg["x"]=(Screen.PrimaryScreen.Bounds.Width*.35/Dpi).ToString();
        cfg["y"]="400";
        pet.Opacity=0;pet.Topmost=false;
        pet.Loaded+=delegate{
            Read<DispatcherTimer>(pet,"clock").Stop();
            Read<Stopwatch>(pet,"elapsed").Reset();
        };
        try{
            pet.Show();pet.UpdateLayout();
            pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            Check(pet.IsLoaded&&pet.Opacity==0&&!Read<Stopwatch>(pet,"elapsed").IsRunning,"test isolation");
            Check(Mirrored,"saved position should face right on startup");
            var outfits=Appearances();
            foreach(int outfit in outfits){
                Call(pet,"Outfit",outfit);
                Call(pet,"CancelReaction");NativeDrops();
                pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            }
        }finally{pet.Close();}
    }
}
