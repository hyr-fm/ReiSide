using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// Exercise real WPF presentation sources. The window never activates and
// stays fully transparent. No user desktop pixels or preferences are read.
internal static partial class Probe {
    static int samples,speaking,travel;
    static double largestY,largestOffset;
    static void Run(){
        Init();
        var cfg=Read<Dictionary<string,string>>(pet,"cfg");
        cfg["top"]="0";cfg["pass"]="1";cfg["full"]="0";
        pet.Opacity=0;pet.Topmost=false;
        pet.Loaded+=delegate{
            Read<DispatcherTimer>(pet,"clock").Stop();
            Read<Stopwatch>(pet,"elapsed").Reset();
        };
        try{
            pet.Show();pet.UpdateLayout();
            pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            Check(pet.IsLoaded&&new WindowInteropHelper(pet).Handle!=IntPtr.Zero&&pet.Opacity==0,"no native window");
            Check(!Read<Stopwatch>(pet,"elapsed").IsRunning,"test runner took over timer");
            var dpi=VisualTreeHelper.GetDpi(pet);Console.WriteLine("Native WPF sources. Device pixels per DIP "+dpi.DpiScaleX);
            using(var log=new StreamWriter("desktop.csv")){
                log.WriteLine("look,left,frame,windowX,windowY,textX,textY,speech");
                foreach(int id in new[]{0,1,2,3,4,5})foreach(bool left in new[]{false,true}){
                    Prepare(id,left);Depart();
                    double maxY=-1e6,minY=1e6,lo=1e6,hi=-1e6,x0=0;
                    bool saw=false;
                    for(int i=0;i<504;i++){
                        if(i==55)Call(life,"Reply","安心一点了吗？我还在。");
                        Pulse();pet.UpdateLayout();
                        if(i%20==0)pet.Dispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
                        var origin=root.PointToScreen(new Point());
                        bool visible=bubble.IsVisible;
                        Point pt=visible?message.PointToScreen(new Point()):new Point(-1,-1);
                        log.WriteLine("{0},{1},{2},{3},{4},{5},{6},{7}",id,left?1:0,i,origin.X,origin.Y,pt.X,pt.Y,visible?1:0);samples++;
                        if(!visible)continue;
                        double rel=pt.X-origin.X;
                        if(!saw){saw=true;x0=rel;}
                        largestOffset=Math.Max(largestOffset,Math.Abs(rel-x0));
                        maxY=Math.Max(maxY,pt.Y);minY=Math.Min(minY,pt.Y);speaking++;
                        lo=Math.Min(lo,pt.X);hi=Math.Max(hi,pt.X);
                    }
                    Check(saw&&hi-lo>55*dpi.DpiScaleX,"caption not traveling");
                    Check(Activity()=="read","unexpected pose");
                    travel++;largestY=Math.Max(largestY,maxY-minY);
                    if(!baseline)Check(maxY-minY<.001&&largestOffset<.001,"native caption drift");
                }
            }
            Console.WriteLine("Native trips {0}, ticks {1}, speech ticks {2}, largest Y span {3:F4}, horizontal attachment error {4:F4} device pixels",travel,samples,speaking,largestY,largestOffset);
        }finally{pet.Close();}
    }
}
