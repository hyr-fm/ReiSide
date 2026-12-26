using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Inspect the published WPF renderer with a fixed motion clock. Measure head
// envelopes from alpha, independent of the actor's chosen placement rectangle.
internal static partial class Probe {
    const int w=120,h=190,k=4;
    static void Prepare(int id){
        actor=(FrameworkElement)Make("Actor");
        Set(actor,"Art",Make("Wardrobe",id));Set(actor,"Pose","walk");
        Set(actor,"Zoom",1.0);
    }
    static RenderTargetBitmap Frame(double steps,double turn,bool left,int count=-1,double unit=24){
        Set(actor,"StepsTaken",steps);Set(actor,"Turn",turn);Set(actor,"Leftward",left);
        if(Has(actor,"SectionSteps")){Set(actor,"SectionSteps",count);Set(actor,"StepWidth",unit);}
        actor.InvalidateVisual();actor.Measure(new Size(w,h));actor.Arrange(new Rect(0,0,w,h));actor.UpdateLayout();
        var result=Render(actor,w,h,k);
        var box=Read<Rect>(actor,"Target");
        Check(box.Left>=0 && box.Right<=w && box.Top>=0 && box.Bottom<=h,"cropped "+box);
        return result;
    }
    static double[] Stats(byte[] v){
        int top=h*k,xMin=w*k,xMax=0,weight=0,floor=-1;double total=0;
        int orphan=0;
        for(int y=0,p=3;y<h*k;y++){
            int runs=0;bool prev=false;
            for(int x=0;x<w*k;x++,p+=4){
                bool ink=v[p]>127;
                if(ink&&!prev)runs++;
                prev=ink;
                if(!ink)continue;
                top=Math.Min(top,y);floor=Math.Max(floor,y);
                if(y<top+.04*180*k || y>top+.15*180*k)continue;
                xMin=Math.Min(xMin,x);xMax=Math.Max(xMax,x);
                total+=x+.5;weight++;
            }
            if(y>top+145*k&&runs>4)orphan++;
        }
        return new[]{(double)top/k,(floor+1.0)/k,(xMax-xMin+1.0)/k,total/weight/k,(double)orphan};
    }
    static void Outline(int id,StreamWriter log){
        var strip=new DrawingVisual();
        double firstX=0,lastX=0,maxDX=0,width=0,maxDW=0,maxFloor=0;
        int ghosts=0;
        using(var dc=strip.RenderOpen()){
            dc.DrawRectangle(Brushes.AliceBlue,null,new Rect(0,0,6*100,2*h));
            for(int j=0;j<=48;j++){
                var bmp=Frame(j,-1,false);
                double[] p=Stats(Pixels(bmp));
                if(j==0){firstX=p[3];}
                if(j>0){maxDW=Math.Max(maxDW,Math.Abs(width-p[2]));maxDX=Math.Max(maxDX,Math.Abs(lastX-p[3]));}
                maxFloor=Math.Max(maxFloor,Math.Abs(p[1]-(h-3)));width=p[2];lastX=p[3];ghosts+=(int)p[4];
                log.WriteLine("{0},{1},{2:F3},{3:F3},{4:F3},{5:F3},{6:F0}",id,j,p[0],p[1],p[2],p[3],p[4]);
                if(j%4==0&&j!=48)dc.DrawImage(bmp,new Rect(100*((j/4)%6)-10,j<24?0:h,w,h));
            }
        }
        Save(Render(strip,600,h*2,3),"cycle"+id+".png");
        Console.WriteLine("Look {0}: head width change {1:F3}, axis change {2:F3}, ground deviation {3:F3} DIP, fragmented rows {4}",id,maxDW,maxDX,maxFloor,ghosts);
        if(!baseline)Check(maxDW<=.5&&maxDX<=.3&&maxFloor<=.8&&Math.Abs(firstX-lastX)<.01,"gait discontinuity");
    }
    static void Control(int id){
        var sheet=new DrawingVisual();
        using(var dc=sheet.RenderOpen()){
            dc.DrawRectangle(Brushes.AliceBlue,null,new Rect(0,0,6*100,3*h));
            for(int j=0;j<18;j++){
                double[] positions={0,2,6,9,12,18,24,29,34,38,41,44,46,47.9,48,48,48,48};
                var bmp=Frame(positions[j],j>=15?.05+.11*(j-15):-1,false,2);
                dc.DrawImage(bmp,new Rect(100*(j%6)-10,h*(j/6),w,h));
            }
        }
        Save(Render(sheet,600,h*3,2),"boundary"+id+".png");
    }
    static void Run(){
        using(var log=new StreamWriter("motion.csv",false,new UTF8Encoding(true))){
            log.WriteLine("look,distance,top,sole,head_width,head_axis,split_rows");
            foreach(int id in Appearances()){
                Prepare(id);Outline(id,log);Control(id);
            }
        }
    }
}
