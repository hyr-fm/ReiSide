using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

// Drive the bundled EXE through its usual entry points. A caption or a
// non-empty fallback drawing alone is not evidence of the intended action.
internal static partial class Probe
{
    static readonly string[] poses={
        "stand","desk","knees","read","sleep",
        "eat","shy","drink","offer","listen","pillow",
        "aside","hand","hair","wave","smile","heart",
        "look","tilt","drawing","flowers","stretch","yawn"};
    static readonly string[] labels={
        "自然站立","托腮","抱膝","读书","小睡",
        "吃饭团","吃饱了","喝水","递水","抬头听","抱枕头",
        "回头","牵手","摸头","挥手","微笑","比心",
        "注视","歪头","画小猫","送花","伸懒腰","打哈欠"};
    static void Settle(string pose){
        Call(pet,"Do",pose);
        for(int i=0;i<25;i++)Pulse();
    }
    static void Trigger(string pose){
        switch(pose){
            case "sleep":Call(pet,"Do","nap");break;
            case "shy":
                // One rice ball in the preceding scene. The third is refused.
                Call(pet,"Do","eat");Call(pet,"Do","eat");break;
            case "offer":Settle("drink");Call(pet,"Tap",false);break;
            case "listen":Settle("read");Call(pet,"Tap",false);break;
            case "aside":case "hand":Settle("stand");Call(pet,"Tap",pose=="hand");break;
            case "hair":Settle("stand");Call(pet,"Do","pat");break;
            case "wave":Call(life,"ReactToMessage","挥手");break;
            case "smile":Call(life,"ReactToMessage","微笑");break;
            case "heart":Call(life,"ReactToMessage","比心");break;
            case "tilt":Call(life,"ReactToMessage","歪头");break;
            case "drawing":Call(life,"ReactToMessage","画只猫");break;
            case "flowers":Call(life,"ReactToMessage","送我一束花");break;
            case "pillow":Call(life,"ReactToMessage","抱枕头");break;
            case "stretch":Call(life,"ReactToMessage","伸懒腰");break;
            case "look":case "yawn":Call(life,"Proactive",pose,"……",6);break;
            default:Call(pet,"Do",pose);break;
        }
    }
    static object Expected(object art,int id,string pose){
        double age=Read<double>(actor,"Age");
        if(pose=="aside")return Call(art,"Aside",age);
        if(pose=="tilt")return Call(art,"Tilt",age);
        if(pose=="wave"&&id==23)return Call(art,"ChibiWave",age);
        if(pose=="pillow")return id==23?Call(art,"ChibiPillow",age):
            art.GetType().GetMethod("Pillow").Invoke(null,new object[]{age});
        foreach(string name in new[]{"Basic","Events","Responses"}){
            var entries=(string[])art.GetType().GetField(name).GetValue(null);
            int i=Array.IndexOf(entries,pose=="heart"?"smile":pose);
            if(i>=0)return name=="Responses"?Call(art,"React",i):
                Read<Array>(art,name=="Basic"?"Still":"Action").GetValue(i);
        }
        throw new InvalidOperationException("Unmapped pose "+pose);
    }
    static void Caption(DrawingContext dc,string text,int x,int y,double size){
        var line=new FormattedText(text,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
            new Typeface("Microsoft YaHei UI"),size,Brushes.MidnightBlue,1);
        dc.DrawText(line,new Point(x-line.Width/2,y));
    }
    static void Run(){
        const int w=174,h=250;
        foreach(int id in Appearances()){
            Init();Prepare(id,false);
            var art=Read<object>(actor,"Art");
            Check(Read<int>(art,"Id")==id,"wrong outfit");
            string outfit=(string)art.GetType().GetMethod("NameOf").Invoke(null,new object[]{id});
            var board=new DrawingVisual();
            using(var dc=board.RenderOpen()){
                dc.DrawRectangle(Brushes.AliceBlue,null,new Rect(0,0,w*6,h*4));
                Caption(dc,"ReiSide",w/2,82,22);
                Caption(dc,outfit,w/2,126,14);
                Caption(dc,poses.Length+" 组画面",w/2,151,13);
                for(int i=0;i<poses.Length;i++){
                    string pose=poses[i],key=id+"/"+pose;
                    Settle("desk");Trigger(pose);
                    for(int f=0;f<44;f++)Pulse();
                    Check(Activity()==pose,key+" showed "+Activity());
                    Check(Call(actor,"Drawing",0)==Expected(art,id,pose),key+" fell back to the wrong frame");
                    if(pose=="hand")Check(Read<double>(actor,"HeartUntil")>Read<double>(actor,"Time"),"missing hearts");
                    var shot=Render(actor,pet.Width,pet.Height,1.5);
                    byte[] pixels=Pixels(shot);int ink=0;
                    for(int p=3;p<pixels.Length;p+=4)if(pixels[p]>127)ink++;
                    Check(ink>500,key+" empty image");
                    int x=(i+1)%6*w,y=(i+1)/6*h;
                    dc.DrawRoundedRectangle(Brushes.White,null,new Rect(x+4,y+4,w-8,h-8),8,8);
                    dc.DrawImage(shot,new Rect(x+(w-pet.Width)/2,y+216-pet.Height,pet.Width,pet.Height));
                    Caption(dc,labels[i],x+w/2,y+218,14);
                }
            }
            Save(Render(board,w*6,h*4,1.25),"actions-"+id+".png");
            Console.WriteLine("{0} | {1} actions matched and painted",outfit,poses.Length);
            pet.Close();frozen.Close();
        }
    }
}
