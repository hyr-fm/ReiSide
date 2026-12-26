using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

internal static partial class Probe {
    static int tests,steps,closure,turns,shifted,one,settled,rises,checks;
    static double maxSlide;
    static StreamWriter report;
    static void Manual(int look,bool left,int frame){
        Prepare(look,left);
        Depart();
        int wait=frame<0?-frame:frame+(baseline?0:14);
        for(int j=0;j<wait;j++)Pulse();
        double x=pet.Left;
        string last=Activity();
        bool walking=last=="walk";
        bool rising=last=="rise";
        if(walking)steps++;
        if(rising)rises++;
        Call(pet,"Do","settle");
        string response=Read<string>(life,"Bubble");
        Check(!String.IsNullOrWhiteSpace(response),"no acknowledgement of stop");
        bool closed=false,turned=false,seated=false;
        double top=0,travel=0;
        int nudges=0;
        var phases=new List<string>();
        var preview=new DrawingVisual();
        bool sample=look==2 && !left&&frame==47;
        using(var dc=preview.RenderOpen()){
            if(sample)dc.DrawRectangle(Brushes.AliceBlue,null,new Rect(0,0,6*166,3*282));
            for(int n=0;n<54;n++){
                Pulse();
                travel=Math.Max(travel,Math.Abs(pet.Left-x));
                string current=Activity();
                if(current=="close")closed=true;
                if(current=="turn"||current=="out")turned=true;
                if(current=="seat")seated=true;
                if(phases.Count<1||phases[phases.Count-1]!=current)phases.Add(current);
                Check(message.Text==response &&bubble.Visibility==Visibility.Visible,"missing reply");
                double y=TextTop();
                if(n>0&&Math.Abs(y-top)>.0001)nudges++;
                top=y;
                var clear=bubble.TransformToAncestor(root).Transform(new Point(0,bubble.ActualHeight));
                var b=Read<Rect>(actor,"Target");
                if(!baseline)Check(clear.Y<=b.Top+.1,"bubble overlaps face on stop");
                if(sample&&n%3==0){
                    int i=n/3;
                    dc.DrawImage(Render(root,166,282,1.5),new Rect((i%6)*166,(i/6)*282,166,282));
                }
                checks++;
            }
        }
        if(sample)Save(Render(preview,6*166,3*282,1.5),"stop.png");
        if(closed)closure++;
        if(turned)turns++;
        if(seated)settled++;
        if(nudges>0)shifted++;
        if(nudges==1)one++;
        maxSlide=Math.Max(maxSlide,travel);tests++;
        Check(Activity()=="desk","did not sit");
        if(!baseline){
            Check(nudges==0&&travel<.001,"drift after stopping");
            Check(seated,"missing sit");
            Check(!walking||turned,"skipped turn");
            Check(!rising||!turned,"turned during interrupted rise");
        }
        report.WriteLine("{0},{1},{2},{3},{4},{5},{6}",look,left?1:0,frame,last,nudges,travel,string.Join(" ",phases));
    }
    static void Run(){
        using(report=new StreamWriter("stop.csv",false,new UTF8Encoding(true))){
            report.WriteLine("look,left,frame,interrupted,relocations,distance,actions");
            foreach(int look in Appearances())
            foreach(bool left in new[]{false,true})
            foreach(int frame in new[]{-1,-6,-11,9,23,29,41,47,52,69,85,102,146,192,253,366,400})
                Manual(look,left,frame);
        }
        int looks=Appearances().Length;
        if(!baseline)Check(steps>=12*looks&&closure>=10*looks&&rises==6*looks,"insufficient coverage");
        Console.WriteLine("Manual stops {0}, ticks {1}, during rise {2}, midstep {3}, closed steps {4}, turns {5}, seated transitions {6}, text moved {7} ({8} once), subsequent horizontal movement {9:F3} DIP",
            tests,checks,rises,steps,closure,turns,settled,shifted,one,maxSlide);
    }
}
