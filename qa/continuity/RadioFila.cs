using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Exercise the embedded art and the production touch and speech code in a
// profile-free Pet. Neither the taskbar nor the desktop pointer is used.
internal static partial class Probe {
    const int outfit=6;
    static int frames,hits;
    static double worstFloor,minGap=Double.MaxValue;
    static int Look {get{return Read<int>(Read<object>(actor,"Art"),"Id");}}
    static Rect Target {get{return Read<Rect>(actor,"Target");}}
    static Rect Bounds(FrameworkElement e){return e.TransformToAncestor(root).TransformBounds(new Rect(e.RenderSize));}

    static void Hit(BitmapSource image,string expected,double x,double y){
        var r=Target;
        if(Read<bool>(actor,"Mirrored"))x=1-x;
        var p=new Point(r.X+r.Width*x,r.Y+r.Height*y);
        byte[] pixel=new byte[4];
        image.CopyPixels(new Int32Rect((int)(p.X*image.DpiX/96),(int)(p.Y*image.DpiY/96),1,1),pixel,4,0);
        Check(pixel[3]>48&&VisualTreeHelper.HitTest(actor,p)!=null,
            Activity()+" missing "+expected+" at "+p);
        CheckLandmark(p,expected);
        hits++;
    }

    // Sample broad bands rather than exact colors so scaling and shadows are
    // harmless, but a fallback to the green dress or brown shoes is caught.
    static void Clothing(byte[] pixels,int width,double dpi,Rect r,string label){
        int blue=0,skirt=0,shoe=0,mostStripes=0;
        for(int row=(int)(r.Top*dpi);row<r.Bottom*dpi;row++){
            double y=((row+.5)/dpi-r.Top)/r.Height;
            int stripes=0;
            bool dark=false;
            for(int x=(int)(r.Left*dpi);x<r.Right*dpi;x++){
                int p=(row*width+x)*4;
                if(pixels[p+3]<175)continue;
                if(y>.27&&y<.56&&pixels[p]>pixels[p+2]+32&&pixels[p+1]<140)blue++;
                if(y>.67&&y<.79){
                    bool ink=pixels[p+2]<155&&pixels[p]>pixels[p+2]+10;
                    if(ink&&!dark)stripes++;
                    dark=ink;
                }
                if(pixels[p]<155||pixels[p+1]<165||pixels[p+2]<170)continue;
                if(y>.67&&y<.79)skirt++;
                if(y>.94)shoe++;
            }
            mostStripes=Math.Max(mostStripes,stripes);
        }
        // Count the narrow navy lines only when the render has enough pixels.
        if(r.Height*dpi>500)Check(mostStripes>=4,label+" missing skirt stripes "+mostStripes);
        double area=r.Width*r.Height*dpi*dpi;
        Check(blue>.015*area&&skirt>.015*area&&shoe>.002*area,
            String.Format("{0} jacket {1:P2}, skirt {2:P2}, shoes {3:P2}",label,blue/area,skirt/area,shoe/area));
    }

    static byte[] Sample(string pose,bool reverse,double dpi){
        Set(actor,"Pose",pose);Set(actor,"FaceRight",reverse);
        actor.InvalidateVisual();
        const string words="雨停了，猫还在檐下。我想把这本书的下一页念给你听。";
        Call(pet,"DisplaySpeech",words);Layout();
        var image=Render(actor,pet.Width,pet.Height,dpi);
        var r=Target;
        string label=String.Format("{0} zoom {1} reverse {2}",pose,Read<double>(actor,"Zoom"),reverse);
        Check(Look==outfit&&Read<bool>(actor,"Mirrored")== reverse,label+" orientation");
        Check(r.Left>=0&&r.Right<=pet.Width&&r.Top>0&&r.Bottom<=pet.Height,label+" clipped "+r);
        var b=Bounds(bubble);
        Check(bubble.Visibility==Visibility.Visible&&message.Text==words&&b.Contains(Bounds(message))&&
              b.Left>=0&&b.Top>=0&&b.Right<=pet.Width&&b.Bottom<r.Top,label+" speech collision");
        minGap=Math.Min(minGap,r.Top-b.Bottom);
        // Exclude the 2/255 hit film. Check the actual supporting shoe even
        // when the other leg is lifted or the body is dipping mid-stride.
        byte[] pixels=Pixels(image);
        int last=pixels.Length-1;
        while(last>0&&pixels[last]<80)last-=4;
        double floor=Math.Abs((last/4/image.PixelWidth+1)/dpi-Read<double>(actor,"Ground"));
        worstFloor=Math.Max(worstFloor,floor);
        Check(last>0&&floor<1.5,label+" floor error "+floor);
        Clothing(pixels,image.PixelWidth,dpi,r,label);
        Hit(image,"head",pose=="desk"?.32:.43,.13);
        if(pose=="stand"){
            Hit(image,"hand",.13,.545);Hit(image,"hand",.87,.545);Hit(image,"shoulder",.5,.26);
        }else if(pose=="desk"){
            Hit(image,"head",.34,.19);Hit(image,"hand",.32,.235);
            Hit(image,"hand",.37,.266);Hit(image,"hand",.23,.43);Hit(image,"shoulder",.68,.285);
        }else if(pose=="read"){
            Hit(image,"book",.5,.34);Hit(image,"hand",.30,.37);Hit(image,"hand",.70,.37);
        }
        frames++;
        return pixels;
    }

    static void Pair(string pose,double dpi){
        var a=Sample(pose,false,dpi);
        var b=Sample(pose,true,dpi);
        int width=(int)(pet.Width*dpi);
        long error=0,weight=0;
        for(int i=0;i<a.Length;i+=4){
            int j=i+4*(width-1-2*(i/4%width));
            for(int c=0;c<4;c++){
                error+=Math.Abs(a[i+c]-b[j+c]);weight+=a[i+c];
            }
        }
        Check(error<.02*weight,pose+" mirror mismatch "+(double)error/weight);
    }

    static void Preview(){
        Call(pet,"Apply",100);
        const int width=144,height=220;
        var board=new DrawingVisual();
        using(var dc=board.RenderOpen()){
            for(int row=0;row<2;row++){
                int col=0;
                foreach(string pose in new[]{"stand","desk","read","hand","wave"}){
                    Call(pet,"DisplaySpeech","");
                    Sample(pose,row==0,2);
                    if(row==0&&pose=="read")Save(Render(root,pet.Width,pet.Height,2),"radio-fila-speech.png");
                    var tile=new Rect(col++*width,row*height,width,height);
                    dc.DrawRectangle(row==0?Brushes.AliceBlue:Brushes.DarkSlateGray,null,tile);
                    dc.PushClip(new RectangleGeometry(tile));
                    dc.DrawImage(Render(actor,pet.Width,pet.Height,2),
                        new Rect(tile.Left+(width-pet.Width)/2,tile.Bottom-18-pet.Height,pet.Width,pet.Height));
                    dc.Pop();
                }
            }
        }
        Save(Render(board,width*5,height*2,2),"radio-fila.png");
    }

    // A motionless upward gaze also passes the stability test. Count the
    // painted irises where the cardigan's lowered eyes meet the supporting
    // palm, independently of the eyelid coordinates supplied by the app.
    static int[] DeskEyes(BitmapSource frame,Rect box,bool flipped){
        int[] eyes=new int[2];
        var p=Pixels(frame);
        for(int y=(int)(box.Top+.165*box.Height);y<box.Top+.21*box.Height;y++)
            for(int x=(int)box.Left;x<box.Right;x++){
                double u=(x+.5-box.Left)/box.Width;
                if(flipped)u=1-u;
                if(u<.26||u>.445)continue;
                int i=4*(y*frame.PixelWidth+x);
                if(p[i+2]>p[i+1]+45&&p[i+2]>p[i]+35&&p[i+1]<140)eyes[u<.34?0:1]++;
            }
        return eyes;
    }
    static void DeskPreview(){
        Call(pet,"Apply",250);
        Set(actor,"Pose","desk");
        const int w=256,h=232;
        var board=new DrawingVisual();
        using(var dc=board.RenderOpen()){
            for(int row=0;row<2;row++){
                bool flipped=row==1;
                Set(actor,"FaceRight",flipped);
                int[] open=null;
                for(int col=0;col<3;col++){
                    Set(actor,"Age",col==2?20.0:1.0);
                    Set(actor,"Blink",col==1?.5:0.0);
                    actor.InvalidateVisual();Layout();
                    var frame=Render(actor,pet.Width,pet.Height,2);
                    var box=Target;box.Scale(2,2);
                    int[] eyes=DeskEyes(frame,box,flipped);
                    Console.WriteLine("Desk {0} stage {1} iris pixels {2}/{3}",flipped?"right":"left",col,eyes[0],eyes[1]);
                    if(col==0){
                        open=eyes;
                        Check(eyes[0]>3&&eyes[1]>8,"missing downcast eyes");
                    }
                    if(col==1)Check(eyes.Sum()>0&&eyes.Sum()<open.Sum(),"eyelids did not lower");
                    if(col==2)Check(eyes[0]<=2&&eyes[1]<=2,"iris visible through closed lid");
                    var tile=new Rect(col*w,row*h,w,h);
                    dc.DrawRectangle(flipped?Brushes.DarkSlateGray:Brushes.AliceBlue,null,tile);
                    dc.PushClip(new RectangleGeometry(tile));
                    dc.DrawImage(frame,new Rect(tile.X+Math.Round(w*.5-box.Left-box.Width*(flipped?.58:.42)),
                        tile.Y+10-Math.Round(box.Top),frame.PixelWidth,frame.PixelHeight));
                    dc.Pop();
                }
            }
        }
        Save(Render(board,w*3,h*2),"radio-fila-desk.png");
        Set(actor,"Age",1.0);Set(actor,"Blink",0.0);
    }
    static byte[] ReadPose(){
        Check(Activity()=="read","did not return to reading");
        Set(actor,"Time",0.0);Set(actor,"Age",1.0);Set(actor,"Blink",0.0);
        actor.InvalidateVisual();Layout();
        return Pixels(Render(actor,pet.Width,pet.Height));
    }

    static void ReturnFromActions(){
        // Focus keeps the test independent of real machine idle time.
        Prepare(outfit,false);Call(life,"Act","read");Pulse();
        var original=ReadPose();
        foreach(string action in new[]{"drink","wave","pillow"}){
            Call(pet,"Do",action);
            for(int i=0;i<8;i++)Pulse(.1);
            Check(Activity()==action&&Look==outfit,"wrong temporary outfit "+action);
            Pulse(Read<double>(life,"Remaining")+.1);
            for(int i=0;i<8;i++)Pulse(.1);
            Check(Look==outfit&&ReadPose().SequenceEqual(original),"changed reading art after "+action);
        }
        foreach(int id in new[]{0,1,2,3,4,5}){
            if(id==5)Call(pet,"ToggleHood");
            else Call(pet,"Outfit",id);
            var old=ReadPose();
            Check(Look==id&&!old.SequenceEqual(original),"unchanged after switching to "+id);
            Call(pet,"Outfit",outfit);
            Check(ReadPose().SequenceEqual(original),"lost selected art");
            Call(pet,"Do","drink");Pulse();
            Call(pet,"Outfit",id==5?4:id);Pulse(8);
            Check(Look==id&&ReadPose().SequenceEqual(old),"old outfit restored incorrectly "+id);
        }
    }

    // Exercise the same settings codec and Pet constructor in two separate
    // processes. The script creates an empty working directory for each run.
    static void SaveChoice(){
        Init();
        var cfg=Read<Dictionary<string,string>>(pet,"cfg");
        cfg["hoodDown"]="1";cfg["nickname"]="模拟档案 = 21";
        Call(pet,"Outfit",4);Check(Look==5,"old coat");
        Call(pet,"Outfit",outfit);
        Call(life,"Save",cfg);
        var shell=assembly.GetType("Shell",true);
        string file=Path.GetFullPath("radio-fila.ini");
        shell.GetMethod("SaveSettings",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{file,cfg});
        Check(File.Exists(file)&&File.ReadAllLines(file).Contains("outfit=radio-fila"),"saved choice");
    }
    static void ReloadChoice(){
        var shell=assembly.GetType("Shell",true);
        var cfg=(Dictionary<string,string>)shell.GetMethod("LoadSettings",BindingFlags.NonPublic|BindingFlags.Static)
            .Invoke(null,new object[]{Path.GetFullPath("radio-fila.ini")});
        var ctor=assembly.GetType("Pet",true).GetConstructor(flags,null,new[]{typeof(bool),cfg.GetType()},null);
        var reopened=(Window)ctor.Invoke(new object[]{true,cfg});
        var figure=Read<object>(reopened,"actor");
        Check(Read<bool>(reopened,"testing")&&Read<object>(reopened,"store")==null,"test profile");
        Check(Read<int>(Read<object>(figure,"Art"),"Id")==outfit&&cfg["nickname"]=="模拟档案 = 21","reload");
        Call(reopened,"Outfit",4);
        Check(Read<int>(Read<object>(figure,"Art"),"Id")==5,"lost hood on restart");
        reopened.Close();
        Console.WriteLine("Fresh process restored the saved outfit, hood preference and unrelated settings.");
    }
    static void Run(){
        if(previousPath=="save"){SaveChoice();return;}
        Check(previousPath=="reload","run RadioFila.ps1 to verify both processes");
        ReloadChoice();
        Init();Call(pet,"Outfit",outfit);
        Set(actor,"Age",1.0);
        DeskPreview();
        Preview();
        Set(actor,"CanTouch",true);
        foreach(int size in new[]{40,100,250}){
            Call(pet,"Apply",size);
            double dpi=size==40?1:size==100?1.5:2;
            foreach(string pose in new[]{"stand","desk","read","hand","wave"})Pair(pose,dpi);
        }
        Console.WriteLine("{0} frames, {1} hits, worst floor error {2:F2} DIP, minimum speech gap {3:F2} DIP",frames,hits,worstFloor,minGap);
        Call(pet,"Apply",100);ReturnFromActions();
        Console.WriteLine("Temporary actions and outfit changes restored the expected reading pixels.");
    }
}
