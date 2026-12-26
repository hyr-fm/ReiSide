using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

internal static partial class Probe
{
    static void Run()
    {
        var cfg=new Dictionary<string,string>{{"top","0"},{"talk","0"}};
        Init(cfg);
        pet.Opacity=0;
        pet.Show();
        Read<DispatcherTimer>(pet,"clock").Stop();
        Read<Stopwatch>(pet,"elapsed").Reset();
        var area=Read<Rect>(pet,"workArea");
        Set(pet,"dock",Enum.ToObject(assembly.GetType("PetEdge"),0));
        Call(pet,"Move",area.Left+(area.Width-pet.Width)/2,area.Top+(area.Height-pet.Height)/2);
        try { CheckChibiOutfits(cfg); }
        finally { pet.Close(); frozen.Close(); }
    }

    static void Drain()
    {
        pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
    }

    static void DesktopTick(double seconds)
    {
        Set(pet, "last", Read<Stopwatch>(pet, "elapsed").Elapsed.TotalSeconds - seconds);
        Set(pet, "lastPaint", -99.0);
        Call(pet, "Tick", null, EventArgs.Empty);
        pet.UpdateLayout();
    }

    // The old outfit must never tilt, and the new one must never jump to a chair.
    static void CheckChibiOutfits(Dictionary<string,string> cfg)
    {
        int routes=0;
        // WPF may report a fractional requested Top after a layout pass,
        // even when the native window has stayed on the very same pixel.
        var origin=root.PointToScreen(new Point());
        foreach(int id in Appearances()){
            if(id==23)continue;
            cfg["hoodDown"]=id==5?"1":"0";
            foreach(string pose in new[]{"stand","desk","knees","read"}){
                Call(pet,"Outfit",id==5?4:id);
                Check(Read<int>(Read<object>(actor,"Art"),"Id")==id,"source outfit "+id);
                Call(pet,"Do",pose);
                for(int i=0;i<7;i++)DesktopTick(.12);
                if(pose=="read")Set(actor,"PageStart",Read<double>(actor,"Time")-.25);
                int generation=Read<int>(life,"Generation"),before=Read<int>(life,"BubbleVersion");
                double age=Read<double>(actor,"Age"),page=Read<double>(actor,"PageTime");
                string label=id+" -> Q "+pose;
                Check(Read<int>(actor,"Transition")==-1&&Read<string>(actor,"Pose")==pose,"setup "+label);
                Call(pet,"Outfit",23);
                Check(Read<int>(Read<object>(actor,"Art"),"Id")==23&&cfg["outfit"]=="chibi-uniform","delayed change "+label);
                Check(Read<int>(life,"BubbleVersion")==before&&Read<string>(actor,"Pose")==pose,"early cue "+label);
                Drain();
                Check(message.Text=="变小了..."&&bubble.IsVisible,"missing caption "+label);
                Check(Read<double>(actor,"Age")==age&&Read<double>(actor,"PageTime")==page,"phase reset "+label);
                Call(pet,"Outfit",23);Drain();
                for(int i=0;i<24;i++){
                    DesktopTick(.12);
                    Check(Read<string>(actor,"Pose")==pose&&Read<int>(actor,"Transition")==-1&&
                          Read<int>(life,"Generation")==generation&&Read<int>(life,"BubbleVersion")==before+1&&
                          root.PointToScreen(new Point())==origin,"extra gesture, cue or movement "+label);
                }
                Call(pet,"Outfit",id==5?4:id);Drain();
                Check(message.Text==""&&Read<string>(actor,"Pose")==pose,"caption on reverse "+label);
                routes++;
            }
        }
        Check(routes==32,"missing source outfit");
        foreach(var to in new[]{"stand","knees"}){
            Call(pet,"Outfit",0);
            Call(pet,"Do",to);DesktopTick(.02);DesktopTick(.15);
            int frame=Read<int>(actor,"Transition");
            Check(frame>=0,"missing active sit or rise");
            Call(pet,"Outfit",23);Drain();
            Check(Read<int>(actor,"Transition")==frame&&Read<string>(actor,"Pose")==to,"interrupted sit or rise");
            for(int i=0;i<6;i++)DesktopTick(.12);
            Check(Read<int>(actor,"Transition")==-1&&Read<string>(actor,"Pose")==to,"unfinished sit or rise");
        }
        Call(pet,"Outfit",0);Call(pet,"Do","nap");DesktopTick(.1);
        int asleep=Read<int>(life,"BubbleVersion");
        Call(pet,"Outfit",23);Drain();
        Check(Read<string>(actor,"Pose")=="sleep"&&Read<int>(life,"BubbleVersion")==asleep,"woke up to announce Q");
        Call(pet,"Do","wake");Call(pet,"Outfit",0);
        Console.WriteLine("Q outfit only: {0} routes, one caption after swap, page phase, rise, sit and sleep OK",routes);
    }
}
