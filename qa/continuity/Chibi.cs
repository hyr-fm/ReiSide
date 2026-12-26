using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

// Exercise the production wardrobe without a live profile, tray or pointer.
internal static partial class Probe {
    const int Q=23;
    const string Key="chibi-uniform";
    static int taps,frames,pairs;
    static int Dress(){return Read<int>(Read<object>(actor,"Art"),"Id");}
    static Rect Box(){return Read<Rect>(actor,"Target");}
    static void Settings(){
        var saved=new Dictionary<string,string>{{"outfit","4"},{"hoodDown","1"},{"scale","125"}};
        var options=(Window)Make("Options",saved);
        var list=Read<ComboBox>(options,"outfit");
        var preview=Read<Image>(options,"portrait");
        var hood=preview.Source;
        var q=list.Items.Cast<object>().Single(item=>Read<int>(item,"Id")==Q);
        list.SelectedItem=q;
        Check(hood!=preview.Source&&saved["outfit"]=="4","preview leaked");
        Check((bool)Call(options,"TrySave")&&saved["outfit"]==Key&&saved["hoodDown"]=="1","save");
        var restored=(Window)Make("Options",new Dictionary<string,string>(saved));
        Check(Read<ComboBox>(restored,"outfit").SelectedItem==q&&Read<Image>(restored,"portrait").Source==preview.Source,"reload");
        Call(options,"Populate",new Dictionary<string,string>{{"outfit","unavailable"}});
        Check(list.SelectedIndex==0,"unknown outfit");
        options.Close();restored.Close();
        Call(pet,"MakeTray");
        var menu=Read<Forms.ContextMenuStrip>(pet,"popup");
        var cfg=Read<Dictionary<string,string>>(pet,"cfg");
        cfg["hoodDown"]="1";
        Call(pet,"Outfit",4);
        Check(Dress()==5,"lowered hood");
        Call(pet,"Populate");
        var choices=((Forms.ToolStripMenuItem)menu.Items["wardrobe"]).DropDownItems;
        choices.OfType<Forms.ToolStripMenuItem>().Single(i=>i.Text=="Q 版校服").PerformClick();
        Check(Dress()==Q&&cfg["outfit"]==Key,"menu selection");
        Call(pet,"Populate");
        choices=((Forms.ToolStripMenuItem)menu.Items["wardrobe"]).DropDownItems;
        Check(choices.OfType<Forms.ToolStripMenuItem>().Single(i=>i.Checked).Text=="Q 版校服","checked item");
        var gestures=((Forms.ToolStripMenuItem)menu.Items["actions"]).DropDownItems.OfType<Forms.ToolStripMenuItem>();
        var names=new[]{"挥挥手","比个心","举起小猫画","送一束花","抱着枕头"};
        var poses=new[]{"wave","smile","drawing","flowers","pillow"};
        for(int i=0;i<names.Length;i++){
            gestures.Single(item=>item.Text==names[i]).PerformClick();
            Check(Read<string>(life,"Pose")==poses[i],"gesture "+names[i]);
        }
        ((Forms.ToolStripMenuItem)choices["coat"]).DropDownItems[1].PerformClick();
        Check(Dress()==5&&cfg["outfit"]=="4","hood was lost");
        cfg["hoodDown"]="0";
        Console.WriteLine("Settings, menu, five gestures, restored hood and fallback OK");
    }
    static BitmapSource FrameAt(string pose,bool flip,double blink=0,double scale=1){
        Set(actor,"Pose",pose);Set(actor,"Transition",-1);Set(actor,"FaceRight",flip);
        Set(actor,"LookX",0.0);Set(actor,"LookY",0.0);
        Set(actor,"Age",1.28);Set(actor,"Time",1.28);Set(actor,"Blink",blink);
        actor.InvalidateVisual();Layout();
        var pic=Render(actor,pet.Width,pet.Height,scale);
        var area=Box();
        Check(area.Left>=0&&area.Right<=pet.Width&&area.Top>0&&area.Bottom<=pet.Height,"crop "+pose+" "+area);
        Check(Read<bool>(actor,"Mirrored")==flip,"facing "+pose);
        frames++;
        return pic;
    }
    static void Hit(BitmapSource img,string expected,double x,double y){
        var b=Box();
        if(Read<bool>(actor,"Mirrored"))x=1-x;
        var pt=new Point(b.Left+b.Width*x,b.Top+b.Height*y);
        var p=new byte[4];
        img.CopyPixels(new Int32Rect((int)pt.X,(int)pt.Y,1,1),p,4,0);
        Check(p[3]>=60,Activity()+" missing "+expected+" at "+x+","+y);
        CheckLandmark(pt,expected);
        taps++;
    }
    static void Samples(string pose,BitmapSource frame){
        Hit(frame,"head",.5,.18);
        switch(pose){
        case "stand":
            Hit(frame,"shoulder",.35,.48);Hit(frame,"hand",.51,.60);Hit(frame,"hand",.73,.55);break;
        case "desk":
            Hit(frame,"hand",.36,.40);Hit(frame,"hand",.70,.40);Hit(frame,"shoulder",.52,.46);break;
        case "knees":Hit(frame,"hand",.26,.72);break;
        case "read":
            Hit(frame,"book",.52,.55);Hit(frame,"hand",.34,.58);Hit(frame,"hand",.70,.58);break;
        case "drink":Hit(frame,"cup",.51,.42);Hit(frame,"hand",.39,.44);break;
        case "offer":Hit(frame,"cup",.50,.52);break;
        case "wave":Hit(frame,"hand",.23,.39);break;
        case "hand":Hit(frame,"hand",.28,.48);break;
        case "stretch":Hit(frame,"hand",.075,.255);Hit(frame,"hand",.925,.235);break;
        case "eat":Hit(frame,"hand",.40,.46);break;
        case "smile":Hit(frame,"hand",.5,.495);break;
        case "drawing":Hit(frame,"hand",.27,.54);Hit(frame,"hand",.74,.54);break;
        case "flowers":Hit(frame,"hand",.5,.60);break;
        case "shy":Hit(frame,"hand",.5,.44);break;
        case "look":Hit(frame,"hand",.5,.60);break;
        case "tilt":Hit(frame,"hand",.33,.42);break;
        case "hair":Hit(frame,"hand",.30,.39);break;
        case "pillow":Hit(frame,"hand",.31,.64);break;
        case "sleep":Hit(frame,"hand",.40,.45);break;
        case "listen":Hit(frame,"hand",.24,.40);Hit(frame,"book",.5,.55);break;
        case "yawn":Hit(frame,"hand",.69,.36);break;
        }
    }
    static readonly string[] poses={"stand","desk","knees","read","stretch","drink","eat","wave","smile","shy","hand","drawing","flowers","pillow","sleep","look","tilt","hair","aside","offer","listen","yawn"};
    // Check the desktop raster itself, including both eyes at minimum size.
    static void Palette(BitmapSource img){
        var area=Box();
        var data=Pixels(img);
        int hair=0,left=0,right=0,cheeks=0;
        for(int y=(int)area.Top;y<area.Top+.42*area.Height;y++)
        for(int x=(int)area.Left;x<area.Right;x++){
            int i=(y*img.PixelWidth+x)*4;
            if(data[i+3]<224)continue;
            int b=data[i],g=data[i+1],r=data[i+2];
            double u=(x+.5-area.Left)/area.Width,v=(y+.5-area.Top)/area.Height;
            if(v<.25&&b>g+6&&b>r+8&&b>150)hair++;
            if(v>.26&&v<.35&&r>g*1.30&&r>b*1.2&&r<215){
                if(u>.24&&u<.45)left++;
                if(u>.55&&u<.76)right++;
            }
            if(v>.32&&v<.39&&r>230&&r-g>26&&b<220)cheeks++;
        }
        Check(hair>=32&&left>=2&&right>=2&&cheeks>=3,
            "lost hair, eyes or blush "+area+" "+hair+" "+left+" "+right+" "+cheeks);
    }
    static void Switches(){
        foreach(int id in new[]{0,1,2,3,4,5}){
            foreach(int size in new[]{40,100,250}){
                Call(pet,"Apply",size);
                Call(pet,"Outfit",id);
                var before=poses.Take(4).Select(p=>Pixels(FrameAt(p,false))).ToArray();
                Call(pet,"Outfit",Q);
                Check(Dress()==Q,"Q not selected");
                FrameAt("stand",false);
                Check(Math.Abs(Box().Height-size*1.8)<1.5,"wrong scale");
                Call(pet,"Outfit",id);
                for(int i=0;i<4;i++)
                    Check(Pixels(FrameAt(poses[i],false)).SequenceEqual(before[i]),"changed original "+id+" "+poses[i]);
            }
        }
        Console.WriteLine("Originals: 72 pixel-identical returns at 40/100/250%");
        Call(pet,"Outfit",Q);
        foreach(int size in new[]{40,60,100,125,175,250}){
            Call(pet,"Apply",size);
            foreach(string p in poses){
                var f=FrameAt(p,false);Samples(p,f);
                var g=FrameAt(p,true);Samples(p,g);
                if(p=="stand"){Palette(f);Palette(g);}
                var a=Pixels(f);var b=Pixels(g);
                int w=f.PixelWidth;
                long sum=0,diff=0;
                for(int i=0;i<a.Length;i+=4){
                    int j=i+4*(w-1-2*(i/4%w));
                    for(int c=0;c<4;c++){sum+=a[i+c];diff+=Math.Abs(a[i+c]-b[j+c]);}
                }
                Check(sum>50000&&diff<.025*sum,"mirror mismatch "+p+" at "+size+" ("+diff+"/"+sum+")");
                pairs++;
            }
        }
        Console.WriteLine("22 poses, {0} mirrored pairs, {1} visible hit checks",pairs,taps);
    }
    static void Pictures(){
        Call(pet,"Apply",100);
        var preview=new DrawingVisual();
        using(var dc=preview.RenderOpen()){
            var group=new[]{"stand","wave","smile","drawing","flowers","pillow"};
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(245,248,253)),null,new Rect(0,0,720,216));
            for(int i=0;i<group.Length;i++){
                var img=FrameAt(group[i],false,0,2);
                dc.DrawImage(img,new Rect(i*116-13,-81,166,282));
            }
        }
        Save(Render(preview,720,216,2),"preview.png");
        var sheet=new DrawingVisual();
        using(var dc=sheet.RenderOpen()){
            for(int i=0;i<24;i++){
                int x=i%6*168,y=i/6*210;
                dc.DrawRectangle((i+i/6)%2==0?Brushes.AliceBlue:Brushes.DarkSlateGray,null,new Rect(x,y,168,210));
                var img=FrameAt(i>=poses.Length?"pillow":poses[i],false,0,2);
                if(i==23){Set(actor,"Age",12.0);actor.InvalidateVisual();Layout();img=Render(actor,166,282,2);}
                dc.PushClip(new RectangleGeometry(new Rect(x,y,168,210)));
                dc.DrawImage(img,new Rect(x+1,y-80,166,282));dc.Pop();
            }
        }
        Save(Render(sheet,1008,840,1.5),"poses.png");
        var face=new DrawingVisual();
        using(var dc=face.RenderOpen()){
            dc.DrawRectangle(Brushes.WhiteSmoke,null,new Rect(0,0,1000,1000));
            for(int i=0;i<4;i++)for(int k=0;k<4;k++){
                var img=FrameAt(poses[i],false,new[]{0.0,.45,1.0,0.0}[k],3);
                if(k==3){
                    Set(actor,"LookX",.7);Set(actor,"PageStart",.67);
                    actor.InvalidateVisual();Layout();img=Render(actor,166,282,3);
                    Set(actor,"PageStart",double.NegativeInfinity);
                }
                int x=k*250,y=i*250;
                dc.PushClip(new RectangleGeometry(new Rect(x,y,250,250)));
                dc.DrawImage(img,new Rect(x-124,y-Box().Top*3,498,846));dc.Pop();
            }
        }
        Save(Render(face,1000,1000),"faces.png");
    }
    static void Trips(){
        int samples=0;
        foreach(bool left in new[]{false,true}){
            var descent=new HashSet<int>();var rise=new HashSet<int>();
            FloorRoute(Q,left,n=>{
                if(Activity()=="rise")rise.Add(Read<int>(actor,"Transition"));
                if(Activity()=="seat")descent.Add(Read<int>(actor,"Transition"));
                Check(Dress()==Q&&Box().Left>0&&Box().Right<pet.Width&&Box().Top>0,"costume lost during seated transition");
                if(bubble.Visibility==Visibility.Visible)
                    Check(bubble.TransformToAncestor(root).Transform(new Point(0,bubble.ActualHeight)).Y<Box().Top,"caption overlaps hair");
                samples++;
            });
            Check(rise.Count==5&&descent.Count==5,"floor transition");
        }
        Console.WriteLine("Standing, ground seat, rise, both directions: {0} samples",samples);
    }
    static void Run(){
        Init();Settings();Switches();Pictures();Trips();
        Console.WriteLine("Q uniform OK, {0} renders",frames);
        pet.Close();frozen.Close();
    }
}
