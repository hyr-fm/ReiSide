using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static partial class Probe {
    static int samples, pixelChecks, moved, altered,overs,lines,maxMoves;
    static double maxShift, minGap=1e6;
    static StreamWriter log;
    static Rect Box(FrameworkElement element){return element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));}
    static void State(string pose,int size){
        Call(life,"ResetBond");Call(life,"Act","auto");
        if(pose=="hand"||pose=="heart")Call(life,"ReactToMessage",pose=="hand"?"牵手":"比心");
        else Call(life,"Act",pose);
        Check(Read<string>(life,"Pose")== (pose=="nap"?"sleep":pose),"speech fixture missed "+pose);
        Set(actor,"HeartUntil",pose=="hand"?1.55:0.0);
        Call(life,"ClearBubble");Set(actor,"Pose",Read<string>(life,"Pose"));
        Set(actor,"Age",1.0);Set(actor,"Time",0.0);Set(actor,"Transition",-1);
        Set(pet,"seen",Read<int>(life,"Generation"));Set(pet,"blinkAt",2.4);
        Call(pet,"Apply",size);Paint(0);Paint(0);
    }
    static void Sample(int id, string pose, int size, double dpi, string words){
        State(pose,size);
        Call(life,"Reply",words);
        double max=-1e6,min=1e6,gap=1e6;
        int changes=0; double last=0;
        byte[] first=null;int changed=0;
        // Include a complete breath, a blink, a page turn and all gait phases.
        int count=dpi==1&&size==100&&id==0?169:30;
        for(int i=0;i<count;i++){
            double t=i*5.36/(count-1);
            Set(actor,"Age",pose=="pillow"?5.7+t:t+6.65);
            Paint(t);samples++;
            Check(bubble.IsVisible||bubble.Visibility==Visibility.Visible,"no bubble");
            Check(message.Text==words,"wrong text");
            var b=Box(bubble);var text=Box(message);
            var r=Read<Rect>(actor,"Target");
            gap=Math.Min(gap,r.Top-b.Bottom);
            if(i>0&&Math.Abs(last-text.Top)>.0001)changes++;
            last=text.Top;
            max=Math.Max(max,last);min=Math.Min(min,last);
            lines=Math.Max(lines,(int)Math.Round(message.ActualHeight/16));
            if(b.Top<-.02||b.Left<-.02||b.Right>pet.Width+.1||b.Bottom>r.Top+.1||!b.Contains(text))overs++;
            if(id==0 && (i%3==0 || (size==100 && dpi==1))){
                // Read the screen-aligned glyph region from the composite, not
                // from an isolated TextBlock whose parent may have moved.
                var image=Render(root,pet.Width,pet.Height,dpi);
                int height=(int)Math.Max(1,Math.Floor(Math.Min(r.Top-2,b.Bottom-3)*dpi));
                int n=height*image.PixelWidth*4;
                var pixels=Pixels(image);
                if(first==null)first=pixels;
                bool diff=false;
                for(int k=0;k<n;k++)if(first[k]!=pixels[k]){diff=true;break;}
                if(diff)changed++;
                pixelChecks++;
                if(size==100 && dpi==1 && (pose=="read"||pose=="hand") && i%12==0)
                    Save(image,"text-"+pose+"-"+i.ToString("000")+".png");
            }
        }
        if(max-min>.0001)moved++;
        maxShift=Math.Max(maxShift,max-min);maxMoves=Math.Max(maxMoves,changes);
        minGap=Math.Min(minGap,gap);altered+=changed;
        log.WriteLine("{0},{1},{2},{3},{4},{5:F4},{6},{7:F3},{8}", id,pose,size,dpi,count,max-min,changes,gap,changed);
        if(id==0 && size==100 && dpi==1)Console.WriteLine("{0}: text drift {1:f3} DIP, position changes {2}, altered frames {3}, minimum gap {4:f2}",pose,max-min,changes,changed,gap);
    }
    static void Transitions(){
        State("read",150);
        Call(life,"Reply","……你忙吧。我在这里。");
        double prev=-1;int changes=0;
        for(int i=0;i<68;i++){
            if(i==6)Set(life,"usual","stand");
            if(i==22)Set(life,"usual","desk");
            if(i==38)Set(life,"usual","stretch");
            Set(actor,"Age",(i<6?1:(i-6)%16)*.08);Paint(i*.08);
            Rect rect=Box(bubble);
            if(prev>0&&Math.Abs(prev-rect.Top)>.001)changes++;
            if(rect.Bottom>Read<Rect>(actor,"Target").Top+.1)overs++;
            prev=rect.Top;
        }
        Console.WriteLine("Unannounced changes of pose during one utterance: "+changes+" bubble relocations");
        if(!baseline)Check(changes<=1,"speech followed a transition");
    }
    static void Run(){
        Init();int scenes=0;
        using(log=new StreamWriter("speech.csv",false,new UTF8Encoding(true))){
            log.WriteLine("outfit,pose,size,render_scale,samples,vertical_drift,changes,min_gap,changed_composites");
            foreach(int id in Appearances()){
                Call(pet,"Outfit",id);
                foreach(int size in new[]{40,100,125,140,250})
                foreach(double dpi in id==0?new[]{1.0,1.25,1.5,2.0}:new[]{1.0})
                foreach(string pose in new[]{"desk","stand","read","hand","heart","nap","pillow","stretch","knees"}){
                    string words=size==40||size==125?"雨停了，猫还在檐下，我想把这本书的下一页念给你听":"安心一点了吗？我还在";
                    Sample(id,pose,size,dpi,words);scenes++;
                }
            }
        }
        Transitions();
        Console.WriteLine("{0} scenes, {1} ticks, {2} moved, largest drift {3:F3} DIP, max changes {4}, {5}/{6} composite frames differ, collisions/clips {7}, minimum gap {8:F2} DIP, up to ~{9} lines",
            scenes,samples,moved,maxShift,maxMoves,altered,pixelChecks,overs,minGap,lines);
        if(!baseline)Check(moved==0 && overs==0 && altered==0,"speech stability regression");
    }
}
