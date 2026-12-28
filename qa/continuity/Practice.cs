using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Security.Cryptography;
using Forms=System.Windows.Forms;

// Exercise the same coordinate-to-interaction dispatch, speech and timing
// as the desktop window. No system cursor events or input injection.
internal static partial class Probe {
    static int presses,samples,bubbles,redirected,stopped;
    static double maxTravel;
    static int Dress(){return Read<int>(Read<object>(actor,"Art"),"Id");}
    static void Press(double height){
        var rect=Read<Rect>(actor,"Target");
        var p=new Point(rect.Left+rect.Width*.5,rect.Top+rect.Height*height);
        int stamp=Read<int>(life,"Generation");
        string pose=Read<string>(life,"Pose");
        Call(pet,"BeginPress",p);
        Call(pet,"UpdatePress",Read<Point>(pet,"initial"),false);
        Call(pet,"Service",.30,false);
        Check(message.Text!=""&&message.Text==Read<string>(life,"Bubble"),"single tap not shown");
        Pulse();
        Check(Read<int>(life,"Generation")==stamp&&Read<string>(life,"Pose")==pose,"tap interrupted "+pose);
        Check(bubble.Visibility==Visibility.Visible&&message.Text!="","unanswered tap");
        presses++;
    }
    static void Stable(int n,string pose){
        string text=message.Text;
        double top=TextTop();
        for(int j=0;j<n;j++){
            Pulse();samples++;
            Check(Read<string>(life,"Pose")==pose,"lost "+pose);
            if(text!=""&&text==message.Text){
                if(Math.Abs(top-TextTop())>.0001)redirected++;
                bubbles++;
            }
        }
    }
    static int touches,drags;
    static Point HeadDown(){
        Rect r=Read<Rect>(actor,"Target");
        var hit=new Point(r.Left+r.Width*.5,r.Top+r.Height*.08);
        Check((bool)Call(pet,"OnHair",hit),"missed hair");
        Call(pet,"BeginPress",hit);
        return new Point(pet.Left+hit.X,pet.Top+hit.Y);
    }
    static void Drag(Vector end,Vector? via=null,double hold=0,bool newReply=false){
        string pose=Read<string>(life,"Pose"),text=Read<string>(life,"Bubble");
        int chats=Read<int>(pet,"openCount"),before=touches;
        string drawing=Read<string>(pet,"reactionPose")??pose;
        Point start=new Point(pet.Left,pet.Top),cursor=HeadDown();
        string label=pose+" drag "+end+" via "+via+" hold "+hold;
        if(hold>0){
            Call(pet,"Service",hold,true);
            Check(touches==before&&Read<string>(life,"Bubble")==text,label+" premature hold response");
            if(newReply){text="我在这里";Call(life,"Reply",text+"。");}
        }
        if(via.HasValue){
            Call(pet,"UpdatePress",cursor+via.Value,true);
            Check((new Point(pet.Left,pet.Top)-start-via.Value).Length<.001,label+" did not follow pointer");
            Call(pet,"Service",3.0,true); // Past both hold timers, still dragging.
        }
        Call(pet,"UpdatePress",cursor+end,false);
        Call(pet,"Service",5.0,true); // Advancing time must not generate a second reply.
        Paint(.5);
        Check((new Point(pet.Left,pet.Top)-start-end).Length<.001,label+" wrong drop position");
        Check(Read<string>(life,"Pose")==pose&&Read<string>(actor,"Pose")==drawing,label+" changed pose");
        Check(touches==before&&Read<int>(pet,"openCount")==chats,label+" triggered interaction");
        Check(message.Text==text&&(bubble.Visibility==Visibility.Visible)==(text!=""),label+" unexpected bubble");
        drags++;
    }
    static void Gestures(){
        Prepare(0,false);
        Set(life,"Record",new Action<string>(e=>{if(e=="pat"||e=="touch")touches++;}));
        const double x=5,y=5;
        int chats=Read<int>(pet,"openCount");
        foreach(string pose in new[]{"desk","read","knees","stand"}){
            Call(pet,"Do",pose);Paint(0);
            // A tap just before a drag must survive, even if the move arrives on release.
            Call(pet,"UpdatePress",HeadDown(),false);Call(pet,"Service",.30,false);
            Drag(new Vector(x,0));
            Drag(new Vector(-x,0),new Vector(-x-1,0),.61);
            Drag(new Vector(0,y),new Vector(0,y),.72);
            Drag(new Vector(0,-y),new Vector(0,-y-3));
            Drag(new Vector(1,0),new Vector(x+2,0));
            Drag(new Vector(-1,0),new Vector(-x-2,0));
        }
        Set(pet,"introPending",true);
        Drag(new Vector(x,-y),null,8.0);
        Drag(new Vector(-x,y),null,1.4);
        Check(!Read<bool>(pet,"introPending"),"startup page after drag");
        Drag(new Vector(12,0),null,.72,true);
        Drag(new Vector(-12,0)); // An unrelated visible reply must survive.
        Call(life,"ClearBubble");
        // No timer or repaint between consecutive drags. Preserve a confirmed tap.
        double left=pet.Left;
        Call(pet,"UpdatePress",HeadDown(),false);Call(pet,"Service",.30,false);
        int before=touches;
        string priorTap=message.Text;
        foreach(double dx in new[]{x,-x,x,-x}){
            left+=dx;
            Call(pet,"UpdatePress",HeadDown()+new Vector(dx,0),false);
            Check(Math.Abs(pet.Left-left)<.001,"lost a consecutive drag");
            drags++;
        }
        Drag(new Vector(),new Vector(x,0));
        Check(touches==before&&Read<int>(pet,"openCount")==chats&&message.Text==priorTap&&priorTap!="","rapid drag chain");
        // Cross the primary screen and visit other displays when available.
        Point origin=new Point(pet.Left,pet.Top);
        double dpi=VisualTreeHelper.GetDpi(pet).DpiScaleX;
        foreach(var screen in Forms.Screen.AllScreens){
            var area=screen.WorkingArea;
            var target=new Point((area.Left+area.Width*.75)/dpi-pet.Width/2,
                                 (area.Top+area.Height*.5)/dpi-pet.Height/2);
            Drag(target-origin);
            Drag(origin-target);
        }
        Call(pet,"Do","read");for(int i=0;i<25;i++)Pulse();
        Drag(new Vector(40,0));
        double drop=pet.Left;Pulse();
        Check(Activity()=="read"&&Math.Abs(pet.Left-drop)<.01,"reading position changed");
        Drag(new Vector(SystemParameters.WorkArea.Right-pet.Width-1-pet.Left,0));
        drop=pet.Left;Pulse();
        Check(Activity()=="read"&&Math.Abs(pet.Left-drop)<.01,"jumped at screen edge");
        Call(pet,"Do","desk");Paint(0);

        // One valid release, then a cancelled press. The cancellation must
        // never suppress or repeat the first response.
        int count=touches;
        Call(pet,"UpdatePress",HeadDown(),false);Call(pet,"Service",.30,false);
        int stamp=Read<int>(life,"BubbleVersion");
        string first=message.Text;
        Check(touches==++count&&first!="","single tap not displayed");
        var cancelled=HeadDown();
        Call(pet,"Service",2.0,true);Call(pet,"CancelPress");
        Call(pet,"UpdatePress",cancelled,false);Call(pet,"Service",5.0,true);
        Check(touches==count&&Read<int>(life,"BubbleVersion")==stamp&&message.Text==first&&
            Read<int>(pet,"openCount")==chats,"lost capture committed a gesture");
        Point at=new Point(pet.Left,pet.Top);
        foreach(Vector jitter in new[]{new Vector(),new Vector(2,-2),new Vector(x-1,y-1)}){
            string prior=message.Text;
            Call(pet,"UpdatePress",HeadDown()+jitter,false);Call(pet,"Service",.30,false);
            Check(touches==count&&Read<int>(life,"BubbleVersion")==++stamp&&message.Text!=prior&&
                message.Text==Read<string>(life,"Bubble"),"tap lost after drag");
        }
        Call(life,"ClearBubble");
        stamp=Read<int>(life,"BubbleVersion");
        Call(pet,"UpdatePress",HeadDown(),false);
        string line=message.Text;
        Call(pet,"UpdatePress",HeadDown(),false);
        Call(pet,"Service",.27,false);
        Check(touches==count&&message.Text==line&&Read<int>(life,"BubbleVersion")==stamp&&
            Read<int>(pet,"openCount")==chats,"double tap touched the pet");
        Point down=HeadDown();
        Call(pet,"Service",.599,true);Check(touches==count&&!Read<bool>(pet,"longPress"),"early hold");
        Call(pet,"Service",.600,true);Check(touches==count&&Read<bool>(pet,"longPress"),"hold threshold");
        Call(pet,"Service",2.39,true);Check(touches==count,"early repeat");
        Call(pet,"Service",2.41,true);
        Call(pet,"UpdatePress",down,false);
        Call(pet,"Service",5.0,true);Paint(0);
        Check(touches==count+1&&bubble.Visibility==Visibility.Visible&&Read<int>(pet,"openCount")==chats,"hold repeat or release");
        Check(new Point(pet.Left,pet.Top)==at,"stationary gestures moved pet");
        Console.WriteLine("Drags {0}, threshold {1} x {2} DIP, displays {3}; stationary taps, double tap and one hold on release passed",drags,x,y,Forms.Screen.AllScreens.Length);
    }
    static void Run(){
        var night=new HashSet<string>();
        double previous=0;
        using(var hash=SHA256.Create()){
            foreach(int id in Appearances()){
                Prepare(id,id%2==1);
                var cfg=Read<Dictionary<string,string>>(pet,"cfg");
                cfg["hoodDown"]=id==5?"1":"0";
                Call(pet,"Outfit",id==5?4:id);
                Check(Dress()==id,"wardrobe state");
                Call(pet,"Do","read");Pulse();
                Set(actor,"Age",6.8);Pulse();
                double before=Read<double>(actor,"PageTime");
                Press(id==23?.55:.33);
                string line=message.Text;
                Check(Activity()=="listen","missing book response");
                Stable(88,"read");
                Check(Activity()=="read","did not resume reading");
                double after=Read<double>(actor,"PageTime");
                Check(before>20&&after>0&&after<1.22,"page did not turn");
                Press(.10);Stable(11,"read");
                Call(life,"ReactToMessage","晚安");Call(life,"Reply","晚安。");Pulse();
                Check(Activity()=="pillow"&&Dress()==id,"night outfit choice overwritten");
                night.Add(Convert.ToBase64String(hash.ComputeHash(Pixels(Render(actor,166,282,1)))));
                Stable(82,"pillow");
                Set(life,"actionLeft",.01);Pulse();
                Check(Activity()=="read"&&Dress()==id,"original outfit not restored");
                double start=pet.Left;
                Press(.07);Stable(45,"read");
                Check(Activity()=="listen","top of the silhouette did not use reading context");
                maxTravel=Math.Max(maxTravel,Math.Abs(pet.Left-start));
                Stable(21,"read");
                Check(Activity()=="read"&&Math.Abs(pet.Left-start)<.01,"failed to return to the book");
                if(id==4||id==5){
                    Call(life,"ReactToMessage",id==4?"放下帽子":"戴上帽子");
                    previous=TextTop();Pulse();
                    Check(Dress()==(id==4?5:4)&&Activity()=="read","lost direction or styling on hood toggle");
                    if(!baseline)Check(Math.Abs(previous-TextTop())<.001,"hood changed text");
                    Call(life,"ReactToMessage",id==4?"戴上帽子":"放下帽子");Pulse();
                    Check(Dress()==id,"lost hood preference");
                }
                Call(life,"ReactToMessage","在这里坐下");Pulse();
                Check(Read<string>(life,"Pose")=="desk","spoken stop");
                start=pet.Left;Stable(48,"desk");
                Check(Activity()=="desk"&&Math.Abs(pet.Left-start)<.01,"walk after spoken stop");
                stopped++;
                Console.WriteLine("Outfit {0}, page {1:F2} -> {2:F2}, book response {3}, night restored {4}",id,before,after,line,Dress());
            }
        }
        Check(night.Count==(HasChibi?2:1),"expected shared original and separate Q night view");
        if(!baseline)Check(redirected==0,"same utterance shifted");
        Console.WriteLine("Coordinate taps {0}, ticks {1}, same-caption ticks {2}, shifted {3}, max travel during 45 post-touch frames {4:F2} DIP, spoken stops {5}, unique night views {6}",presses,samples,bubbles,redirected,maxTravel,stopped,night.Count);
        if(!baseline)Gestures();
    }
}
