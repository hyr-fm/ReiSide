using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Security.Cryptography;

// Exercise the same coordinate-to-interaction dispatch, speech and timing
// as the desktop window. No system cursor events or input injection.
internal static partial class Probe {
    static int presses,samples,bubbles,redirected,stopped;
    static double maxTravel;
    static int Dress(){return Read<int>(Read<object>(actor,"Art"),"Id");}
    static void Press(string zone,double height){
        var rect=Read<Rect>(actor,"Target");
        var p=new Point(rect.Left+rect.Width*.5,rect.Top+rect.Height*height);
        var picked=(string)Call(pet,"Zone",p);
        Check(picked==zone,"picked "+picked+" instead of "+zone);
        int stamp=Read<int>(life,"Generation");
        string pose=Read<string>(life,"Pose");
        Set(pet,"initial",new Point(p.X+pet.Left,p.Y+pet.Top));Set(pet,"clickZone",picked);
        Call(pet,"QueueTouch");Set(pet,"clickDue",-1.0);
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
    static void Run(){
        var night=new HashSet<string>();
        double previous=0;
        using(var hash=SHA256.Create()){
            for(int id=0;id<6;id++){
                Prepare(id,id%2==1);
                var cfg=Read<Dictionary<string,string>>(pet,"cfg");
                cfg["hoodDown"]=id==5?"1":"0";
                Call(pet,"Outfit",Math.Min(id,4));
                Check(Dress()==id,"wardrobe state");
                Call(pet,"Do","read");Pulse();
                Set(actor,"Age",6.8);Pulse();
                double before=Read<double>(actor,"PageTime");
                Press("book",.33);
                string line=message.Text;
                Stable(25,"read");
                double after=Read<double>(actor,"PageTime");
                Check(before>20&&after>0&&after<1.22,"page did not turn");
                Press("head",.10);Stable(11,"read");
                Call(life,"ReactToMessage","晚安");Call(life,"Reply","晚安。");Pulse();
                Check(Activity()=="pillow"&&Dress()==id,"night outfit choice overwritten");
                night.Add(Convert.ToBase64String(hash.ComputeHash(Pixels(Render(actor,166,282,1)))));
                Stable(82,"pillow");
                Set(life,"actionLeft",.01);Pulse();
                Check(Activity()=="read"&&Dress()==id,"original outfit not restored");
                Depart();for(int j=0;j<73;j++)Pulse();
                Press("head",.07);
                double start=pet.Left;Stable(45,"walk");
                maxTravel=Math.Max(maxTravel,Math.Abs(pet.Left-start));
                Check(Math.Abs(pet.Left-start)>20,"touch froze walking");
                if(id>=4){
                    Call(life,"ReactToMessage",id==4?"放下帽子":"戴上帽子");
                    previous=TextTop();Pulse();
                    Check(Dress()==(id==4?5:4)&&Activity()=="walk","lost direction or styling on hood toggle");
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
        Check(night.Count==1,"night must use shared house outfit");
        if(!baseline)Check(redirected==0,"same utterance shifted");
        Console.WriteLine("Coordinate taps {0}, ticks {1}, same-caption ticks {2}, shifted {3}, max travel during 45 post-touch frames {4:F2} DIP, spoken stops {5}, unique night views {6}",presses,samples,bubbles,redirected,maxTravel,stopped,night.Count);
    }
}
