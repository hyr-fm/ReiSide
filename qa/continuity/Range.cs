using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;

// Every integer zoom allowed by Options; a long local reply and a full-width
// 26-character chat preview with an ellipsis. No account or AI API is used.
internal static partial class Probe {
    static int panels,clipped,bumped,wrapped,cut;
    static double minTop=1000,maxBottom=-1000;
    static StreamWriter log;
    static void RenderText(int size,string pose,string words){
        Set(life,"temporary",pose);
        Set(actor,"Pose",pose);Set(actor,"Age",.4);Set(actor,"Transition",-1);
        Set(actor,"HeartUntil",pose=="hand"?3.0:0.0);
        Set(pet,"seen",Read<int>(life,"Generation"));
        Call(life,"Reply",words);
        // Replace a visible line directly, as happens for two quick taps.
        Paint(.1);
        double prev=-1;
        for(int i=0;i<2;i++){
            if(i>0){Set(actor,"Age",3.1);Paint(3.1);}
            Rect b=bubble.TransformToAncestor(root).TransformBounds(new Rect(bubble.RenderSize));
            Rect t=message.TransformToAncestor(root).TransformBounds(new Rect(message.RenderSize));
            var head=Read<Rect>(actor,"Target").Top;
            if(i>0&&Math.Abs(t.Top-prev)>.001)bumped++;
            prev=t.Top;
            if(b.Top<-.01||b.Left<-.01||b.Right>pet.Width+.01||b.Bottom>head+.01||!b.Contains(t)){
                if(clipped<10)Console.WriteLine("clip {0} {1} {2} {3}",size,pose,b,t);
                log.WriteLine("{0},{1},{2:F3},{3:F3},{4:F3},{5:F3},{6}",size,pose,b.Top,head-b.Bottom,t.Width,t.Height,
                    Read<int>(Read<object>(actor,"Art"),"Id"));
                clipped++;
            }
            if(message.ActualHeight>41)wrapped++;
            if(message.ActualHeight+.01<message.DesiredSize.Height||VisualTreeHelper.GetClip(message)!=null)cut++;
            minTop=Math.Min(minTop,b.Top);maxBottom=Math.Max(maxBottom,b.Bottom-head);
            panels++;
        }
    }
    static void Run(){
        Init();
        using(log=new StreamWriter("range.csv",false,new UTF8Encoding(true))){
            log.WriteLine("scale,pose,bottom_space,head_gap,text_width,text_height,outfit");
            foreach(int outfit in HasChibi?new[]{0,23}:new[]{0}){
                Call(pet,"Outfit",outfit);
                for(int size=40;size<=250;size++){
                    Call(pet,"Apply",size);
                    foreach(var pose in new[]{"stand","stretch","hand","heart","read","sleep","pillow","aside","tilt","desk","knees","wave","listen","drink","drawing","shy",
                        "eat","smile","flowers","look","hair","offer","yawn"})
                    foreach(var text in new[]{"……我陪你。","雨停了，猫还在檐下。我想把这本书的下一页念给你听。","一二三四五六七八九十一二三四五六七八九十一二三四五六…"}){
                        RenderText(size,pose,text);
                    }
                    // Deliberately close and re-open in the same dispatcher cycle.
                    RenderText(size,"stretch","我在。");
                    Call(pet,"DisplaySpeech","");
                    RenderText(size,"stretch","雨停了，猫还在檐下。我想把这本书的下一页念给你听。");
                }
            }
        }
        Console.WriteLine("211 integer sizes, {0} sampled layouts, {1} three-line layouts, {2} clips, {3} moves, {4} internal clips, smallest top gap {5:F2}, smallest face gap {6:F2} DIP",panels,wrapped,clipped,bumped,cut,minTop,-maxBottom);
        if(!baseline)Check(clipped==0&&bumped==0&&cut==0,"zoom layout regression");
    }
}
