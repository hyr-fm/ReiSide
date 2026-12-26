using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

// Exercise real WPF windows at zero opacity. Screen coordinates are passed
// directly to the drag handlers. No cursor movement or desktop capture.
internal static partial class Probe
{
    static int drops,poses,holes;
    static double worst;
    static Rect Body {get{return Read<Rect>(pet,"Body");}}
    static Rect Figure {get{return Read<Rect>(pet,"Figure");}}
    static Rect Area {get{return Read<Rect>(pet,"workArea");}}
    static int Dock {get{return Convert.ToInt32(Read<object>(pet,"dock"));}}

    static void OpenPet(Dictionary<string,string> cfg)
    {
        Init(cfg);
        pet.Opacity=0;
        pet.Show();
        Read<DispatcherTimer>(pet,"clock").Stop();
        Read<Stopwatch>(pet,"elapsed").Reset();
        Call(pet,"MakeTray");
        pet.UpdateLayout();
    }
    static void CheckEdge(int flags,string label)
    {
        var f=Figure;var a=Area;
        Check(Dock==flags,label+" dock "+Dock+" expected "+flags);
        // Native HWNDs are rounded to physical pixels.
        a.Inflate(.55,.55);
        Check(a.Contains(f),label+" cropped "+f+" in "+a);
        if((flags&1)!=0)Check(Math.Abs(f.Left-a.Left)<1.1,label+" left");
        if((flags&2)!=0)Check(Math.Abs(f.Right-a.Right)<1.1,label+" right");
        if((flags&4)!=0)Check(Math.Abs(f.Top-a.Top)<1.1,label+" top");
        if((flags&8)!=0)Check(Math.Abs(f.Bottom-a.Bottom)<1.1,label+" bottom");
    }
    static void Drop(Rect area,int edge,double gap)
    {
        var b=Body;
        double x=(edge&1)!=0?area.Left+gap:(edge&2)!=0?area.Right-b.Width-gap:area.Left+area.Width*.5;
        double y=(edge&4)!=0?area.Top+gap:(edge&8)!=0?area.Bottom-b.Height-gap:area.Top+area.Height*.5;
        var grab=new Point(b.Left+b.Width*.5,b.Top+b.Height*.35);
        var pointer=new Point(x+grab.X-b.Left,y+grab.Y-b.Top);
        Call(pet,"BeginPress",grab);
        Call(pet,"UpdatePress",pointer+new Vector(20,20),true);
        Call(pet,"UpdatePress",pointer,true);
        Check(Dock==0,"snap during drag");
        if(gap>=0)Check(Math.Abs(Figure.Left-x)<.55&&Math.Abs(Figure.Top-y)<.55,
            "drag lag "+edge+" gap "+gap+" target "+x+","+y+" actual "+Figure+" pointer "+pointer+" area "+Area);
        Call(pet,"UpdatePress",pointer,false);
        pet.UpdateLayout();
        CheckEdge(gap<=6?edge:0,"drop "+edge+" gap "+gap);
        Check(Area==area,"wrong work area");
        drops++;
    }
    static void Pose(string name)
    {
        Set(actor,"Pose",name);Set(actor,"Transition",-1);Set(actor,"Time",Math.PI/3.34);
        Call(pet,"RefreshBody",false);
        actor.InvalidateVisual();pet.UpdateLayout();
    }
    static void PixelsAtEdges(string label)
    {
        var b=Body;
        Set(actor,"CanTouch",false);actor.InvalidateVisual();pet.UpdateLayout();
        var frame=Render(actor,pet.Width,pet.Height);
        var image=Pixels(frame);
        int w=frame.PixelWidth,h=frame.PixelHeight;
        int l=w,t=h,r=0,d=0;
        for(int y=0,i=3;y<h;y++)for(int x=0;x<w;x++,i+=4)if(image[i]>64){
            l=Math.Min(x,l);r=Math.Max(x+1,r);t=Math.Min(y,t);d=Math.Max(y+1,d);
        }
        Check(l<r&&t<d,label+" empty");
        double gap=Math.Max(Math.Max(Math.Abs(l-b.Left),Math.Abs(r-b.Right)),
            Math.Max(Math.Abs(t-b.Top),Math.Abs(d-b.Bottom)));
        worst=Math.Max(worst,gap);
        if(gap>2)Console.WriteLine("{0} crop {1} pixels {2},{3} to {4},{5}",label,b,l,t,r,d);
        Set(actor,"CanTouch",true);
        actor.InvalidateVisual();pet.UpdateLayout();
        var contact=Pixels(Render(actor,pet.Width,pet.Height));
        for(int y=t+2;y<d-2;y+=3)for(int x=l+2;x<r-2;x+=3){
            int i=4*(x+y*w)+3;
            if(image[i]!=0||contact[i]==0){if(image[i]==0)holes++;continue;}
            bool empty=true;
            for(int v=-2;v<=2;v++)for(int u=-2;u<=2;u++)
                if(image[i+4*(u+v*w)]!=0)empty=false;
            Check(!empty,label+" transparent point blocked at "+x+","+y);
        }
        poses++;
    }
    static void Caption(){
        Call(pet,"DisplaySpeech","雨停了，猫还在檐下。我想把这本书的下一页念给你听。");
        var host=Read<Window>(pet,"speechHost");
        host.UpdateLayout();
        Rect panel=Read<Rect>(pet,"SpeechBounds");
        Rect area=Area;area.Inflate(1,1);
        Check(host.IsVisible&&host.Opacity==0&&panel.Height>12&&area.Contains(panel)&&
            !panel.IntersectsWith(Figure),"caption at "+Dock+" "+panel+" vs "+Figure);
        Check(VisualTreeHelper.GetClip(message)==null&&message.ActualHeight+.01>=message.DesiredSize.Height,"text clipped");
        Call(pet,"DisplaySpeech","");
        Check(!host.IsVisible,"caption stayed up");
    }
    static void Advance(double dt,int edge){
        Set(pet,"last",-dt);Set(pet,"lastPaint",-99.0);
        Call(pet,"Tick",null,EventArgs.Empty);pet.UpdateLayout();
        CheckEdge(edge,"reaction "+Read<string>(actor,"Pose"));
    }
    static void Reactions(int edge){
        Drop(Area,edge,0);
        foreach(var pair in new Dictionary<string,string>{{"desk","desk"},{"knees","knees"},
            {"stand","aside"},{"read","listen"},{"drink","offer"}}){
            Call(pet,"Do",pair.Key);
            for(int k=0;k<8;k++)Advance(.1,edge);
            Call(pet,"Tap",false);Advance(.1,edge);
            Check(Read<string>(actor,"Pose")==pair.Value,"missing "+pair.Key);
            for(int k=0;k<20;k++)Advance(.1,edge);
            Check(Read<string>(actor,"Pose")==pair.Key,"did not restore after "+pair.Key);
        }
    }
    static void FreePosition(){
        Call(pet,"Do","drink");Advance(.1,Dock);
        Drop(Area,5,7);
        Point origin=new Point(pet.Left,pet.Top);
        Call(pet,"Tap",false);Advance(.1,0);
        Check(Read<string>(actor,"Pose")=="offer","missing taller reaction");Advance(2.1,0);
        Check(Read<string>(actor,"Pose")=="drink"&&(origin-new Point(pet.Left,pet.Top)).Length<1.1,
            "temporary reaction moved a non-docked pet from "+origin+" to "+pet.Left+","+pet.Top);
    }
    static void Run()
    {
        var cfg=new Dictionary<string,string>{{"pass","0"},{"top","0"},{"scale","140"}};
        OpenPet(cfg);
        try {
            foreach(var screen in Forms.Screen.AllScreens){
                var box=screen.WorkingArea;
                double dpi=VisualTreeHelper.GetDpi(pet).DpiScaleX;
                var area=new Rect(box.Left/dpi,box.Top/dpi,box.Width/dpi,box.Height/dpi);
                foreach(int edge in new[]{1,2,4,8,5,6,9,10}){
                    foreach(double gap in new[]{7.0,6.0,-2.0})Drop(area,edge,gap);
                    Caption();
                }
                Console.WriteLine("Screen "+area+" | four sides and corners, 7/6/-2 DIP, captions OK");
            }
            Call(life,"Focus",15);
            foreach(int id in Appearances()){
                cfg["hoodDown"]=id==5?"1":"0";
                var before=Read<string>(actor,"Pose");
                Call(pet,"Outfit",id==5?4:id);
                Check(Read<string>(actor,"Pose")==before,"outfit interrupted pose");
                CheckEdge(10,"outfit "+id);
                Check(Read<int>(Read<object>(actor,"Art"),"Id")==id,"wrong outfit "+id);
                Reactions(5);Reactions(10);
                FreePosition();Drop(Area,10,0);
                foreach(int size in new[]{40,100,140,250}){
                    Call(pet,"SetSize",size);
                    foreach(string name in new[]{"desk","stand","knees","read"}){
                        Pose(name);
                        string label=id+" "+size+" "+name;
                        CheckEdge(10,label);
                        PixelsAtEdges(label);
                    }
                    Drop(Area,5,0);Caption();
                    Pose("stand");CheckEdge(5,"stand");
                    var top=pet.Top;
                    Set(actor,"Time",3.0);
                    Call(pet,"RefreshBody",true);
                    Check(pet.Top==top,"breathing moved window");
                    Pose("knees");CheckEdge(5,"seated");
                    Drop(Area,10,0);
                }
            }
            Drop(Area,5,2);Call(pet,"StorePosition");
            pet.Close();OpenPet(cfg);
            CheckEdge(5,"restored");
            Call(pet,"SetSize",100);CheckEdge(5,"resized");
            Call(pet,"Recall");CheckEdge(10,"recalled");
            Console.WriteLine("{0} drops, {1} renders, {2} transparent samples, largest gap {3:F2} DIP; 90 tap reactions",drops,poses,holes,worst);
            Check(holes>1000&&worst<=2,"visible edge or transparent holes");
        } finally {pet.Close();}
    }
}
