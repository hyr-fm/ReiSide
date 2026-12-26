using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Run the actual dispatcher tick against the embedded artwork without an HWND.
internal static partial class Probe
{
    static int routes,frames,bridges;
    static readonly int[] samples={0,3,6,9,12,16,21,31,40,46,50,54,57,60,63};
    static readonly DrawingVisual strip=new DrawingVisual();
    static DrawingContext review;
    static void Sample(int id,string pose,string zone,int frame){
        int col=Array.IndexOf(samples,frame);
        if(col<0)return;
        int row=pose=="knees"?0:pose=="stand"&&zone=="tap"?1:
            pose=="drink"?2:pose=="read"&&zone=="tap"?3:pose=="desk"?4:-1;
        if(row<0)return;
        if(id==23)row+=5;
        review.DrawImage(Render(actor,pet.Width,pet.Height),
            new Rect((col*132-17)*.8,(row*220-66)*.8,pet.Width*.8,pet.Height*.8));
    }
    static void Route(int id,string pose,string zone,string response,bool flipped)
    {
        Call(pet,"Do",pose);
        for(int i=0;i<7;i++)Pulse(.11);
        Check(Activity()==pose,"setup "+pose);
        Set(actor,"FaceRight",flipped);
        if(pose=="read")Set(actor,"PageStart",Read<double>(actor,"Time")-.37);
        int stamp=Read<int>(life,"Generation");
        double age=Read<double>(actor,"Age"),page=Read<double>(actor,"PageTime");
        var label=id+" "+pose+" -> "+zone+" "+flipped;
        Call(pet,"Tap",zone=="hold");Pulse(0);
        int notice=Read<int>(life,"BubbleVersion");
        double top=TextTop();
        var enter=new List<int>();
        var exit=new List<int>();
        bool held=false,heart=false;
        object neutral=null,peak=null,last=null;
        for(int i=0;i<=63;i++){
            if(i!=0)Pulse();
            Check(Read<string>(life,"Pose")==pose&&Read<int>(life,"Generation")==stamp,label+" replaced original");
            Check(Read<int>(life,"BubbleVersion")==notice&&message.Text.Length>0,label+" extra reply");
            Check(Math.Abs(TextTop()-top)<.01,label+" bubble moved");
            Check(Math.Abs(Read<double>(actor,"Ground")-(pet.Height-3))<.01,label+" lost ground");
            Check(Read<Rect>(actor,"Target").Top>top+message.ActualHeight,label+" text overlap");
            if((id==0||id==23)&&!flipped)Sample(id,pose,zone,i);
            frames++;
            if(id==23)Check(Read<bool>(actor,"Mirrored")==Read<bool>(actor,"FaceRight"),label+" Q toy flipped");
            int frame=Read<int>(actor,"Transition");
            if(frame>=0){
                var path=held?exit:enter;
                if(path.Count==0||path[path.Count-1]!=frame)path.Add(frame);
            }else if(Activity()==response){
                held=true;
                if(Read<double>(actor,"HeartUntil")>Read<double>(actor,"Time"))heart=true;
                last=Call(actor,"Drawing",0);
                if(neutral==null)neutral=last;
                if(i==31)peak=last;
            }
        }
        Check(held&&peak!=null&&heart==(response=="hand"),label+" missing response or hearts");
        if(response=="aside"||response=="listen")
            Check(neutral!=peak&&last==neutral,label+" return frames missing");
        bool up=pose=="stand",standing=response=="hand"||response=="aside"||response=="offer"&&id!=23;
        int count=pose=="knees"?(standing?5:3):up==standing?0:4;
        Check(enter.Count==count&&exit.Count==count,label+" transition length "+enter.Count+"/"+exit.Count);
        for(int i=0;i<count;i++){
            Check(enter[i]==exit[count-1-i],label+" discontinuous return");
            if(i>0)Check(Math.Abs(enter[i]-enter[i-1])==1,label+" skipped panel");
        }
        Check(Activity()==pose&&Read<double>(actor,"Age")==age,label+" lost initial phase");
        if(pose=="read")Check(Math.Abs(page-Read<double>(actor,"PageTime"))<.001,label+" page reset");
        Check(Read<double>(actor,"HeartUntil")==0,label+" stale hearts");
        if(count>0)bridges++;
        routes++;
    }

    static void Interruptions(){
        Prepare(0,false);
        Call(pet,"Do","read");Pulse();
        Set(actor,"Age",6.74);
        Set(actor,"PageStart",Read<double>(actor,"Time")-.38);
        Call(pet,"Tap",false);Pulse(0);
        for(int i=0;i<24;i++)Pulse();
        double left=Read<double>(pet,"reactionLeft");
        Call(pet,"Tap",false);Pulse();
        Call(pet,"Do","pat");Pulse();
        Call(pet,"Tap",true);Pulse();
        Check(Math.Abs(left-Read<double>(pet,"reactionLeft")-.096)<.001&&Activity()=="listen",
            "repeat, pat or hold changed the timeline");
        for(int i=27;i<63;i++)Pulse();
        Check(Activity()=="read"&&Math.Abs(Read<double>(actor,"Age")-6.74)<.001&&
            Math.Abs(Read<double>(actor,"PageTime")-.38)<.001,"lost the original page across taps");
        Call(pet,"Do","stand");Pulse();
        int before=Read<int>(life,"BubbleVersion");
        Call(pet,"Tap",false);
        Check(Read<int>(life,"BubbleVersion")==before+1&&message.Text==Read<string>(life,"Bubble"),"waiting for rise before speaking");
        Pulse();
        Check(Activity()=="rise"&&Read<int>(life,"BubbleVersion")==before+1,"tap interrupted rising");
        for(int i=0;i<23;i++)Pulse();
        Check(Activity()=="stand"&&Read<string>(pet,"reactionPose")==null&&
            Read<int>(life,"BubbleVersion")==before+1,"played a second gesture after standing up");
        for(int i=0;i<55;i++)Pulse();
        Call(pet,"Tap",true);Pulse();
        Check(Activity()=="hand","long press while standing");
        Call(pet,"Do","nap");Pulse();
        Check(Activity()=="sleep"&&Read<double>(actor,"HeartUntil")==0,"sleep did not cancel gesture");
        Call(pet,"Tap",false);Pulse();
        Check(Activity()=="sleep"&&Read<bool>(life,"Napping"),"tap woke sleeper");
        Call(pet,"Do","wake");
    }

    static void Seated(int id,string pose,bool flipped){
        Call(pet,"Do",pose);
        for(int i=0;i<7;i++)Pulse(.11);
        Set(actor,"FaceRight",flipped);
        Set(pet,"blinkAt",Read<double>(pet,"phase")+10);
        double age=Read<double>(actor,"Age");
        int stamp=Read<int>(life,"Generation");
        Call(pet,"Tap",false);Pulse(0);
        int notices=Read<int>(life,"BubbleVersion");
        double highest=0;
        for(int i=0;i<=63;i++){
            if(i>0)Pulse();
            highest=Math.Max(highest,Read<double>(actor,"Blink"));
            Check(Activity()==pose&&Read<string>(pet,"reactionPose")==null&&Read<int>(life,"Generation")==stamp,
                "seated tap switched activity");
            Check(message.Text!=""&&Read<int>(life,"BubbleVersion")==notices,"seated line missing or repeated");
            if((id==0||id==23)&&!flipped)Sample(id,pose,"tap",i);
            frames++;
        }
        Check(highest>.9&&Read<double>(actor,"Blink")==0&&Read<double>(actor,"Age")>age+2,"blink stalled");
        routes++;
    }

    static void CupAtLastFrame(){
        Prepare(0,false);
        Call(life,"Focus",15);Call(pet,"Do","drink");Pulse(0);
        Set(life,"actionLeft",.08);
        double focus=Read<double>(life,"FocusLeft");
        Call(pet,"Tap",false);
        Check(Read<string>(pet,"reactionPose")=="offer"&&message.Text!="","offer did not begin at release");
        Pulse();
        for(int i=0;i<62;i++){
            Pulse();
            Check(Read<string>(pet,"reactionPose")=="offer","sip cut the offer short");
        }
        Pulse();
        Check(Activity()=="drink"&&Read<double>(life,"FocusLeft")<focus-2,"lost sip or paused the focus timer");
        for(int i=0;i<4;i++)Pulse();
        Check(Activity()=="read","sip did not finish after offer");
    }

    static void Run(){
        review=strip.RenderOpen();
        review.DrawRectangle(Brushes.AliceBlue,null,new Rect(0,0,1584,1760));
        foreach(int id in Appearances()){
            Prepare(id,false);
            foreach(bool flipped in new[]{false,true}){
                Seated(id,"desk",flipped);Seated(id,"knees",flipped);
                foreach(string touch in new[]{"tap","hold"}){
                    Route(id,"stand",touch,touch=="hold"?"hand":"aside",flipped);
                    Route(id,"read",touch,"listen",flipped);
                    Route(id,"drink",touch,"offer",flipped);
                }
            }
        }
        review.Close();
        Save(Render(strip,1584,1760),"reactions.png");
        CupAtLastFrame();
        Interruptions();
        Console.WriteLine("{0} routes, {1} reversible seat changes, {2} frames. Repeats, interruptions, page phase and sleep OK.",routes,bridges,frames);
    }
}
