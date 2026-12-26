using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Collections.Generic;

internal static partial class Probe {
    static int samples,landings,lifts,drifts;
    static double maxDrop,maxRise,maxShift;
    static void Run(){
        var board=new DrawingVisual();
        int[] looks=Appearances();
        int routes=2*looks.Length;
        using(var log=new StreamWriter("floor.csv",false,new UTF8Encoding(true)))
        using(var dc=board.RenderOpen()){
            dc.DrawRectangle(Brushes.AliceBlue,null,new Rect(0,0,8*126,looks.Length*190));
            log.WriteLine("look,left,i,pose,panel,screen_x,head_top,head_axis,bubble_y,shoe_x");
            for(int row=0;row<looks.Length;row++)foreach(bool left in new[]{false,true}){
                int id=looks[row];
                double prev=-1,oldX=-1,yText=-1;
                int slot=0;
                var up=new HashSet<int>();var down=new HashSet<int>();
                FloorRoute(id,left,n=>{
                    var key=Activity();
                    var area=Read<Rect>(actor,"Target");
                    int panel=Read<int>(actor,"Transition");
                    if(!baseline){
                        Check(area.Left>1&&area.Right<165&&area.Bottom<282,"figure clipped");
                        if(panel>=0)Check(Read<bool>(actor,"FloorSeat"),"stray stool");
                    }
                    if(key=="rise")up.Add(panel);
                    if(key=="seat")down.Add(panel);
                    bool talking=bubble.Visibility==Visibility.Visible;
                    double top=talking?TextTop():-1;
                    if(talking){
                        if(yText<0)yText=top;
                        if(Math.Abs(top-yText)>.001)drifts++;
                        var b=bubble.TransformToAncestor(root).Transform(new Point(0,bubble.ActualHeight));
                        if(!baseline)Check(b.Y<=area.Top+.05,"caption touched hair");
                    }
                    // At each actual change of silhouette, measure the
                    // centre of the hair, excluding elbows and stool legs.
                    if(n>=62&&n<=143){
                        var bmp=Render(actor,166,282,2);var p=Pixels(bmp);
                        int x0=332,x1=0,y0=564,y1=0;
                        for(int y=0,k=3;y<564;y++)for(int x=0;x<332;x++,k+=4)if(p[k]>130){
                            y0=Math.Min(y0,y);y1=Math.Max(y1,y);
                            if(y>y0+10&&y<y0+43){x0=Math.Min(x0,x);x1=Math.Max(x1,x);}
                        }
                        Check(y1>=554&&y1<=560&&x0<x1,"missing feet or face");
                        double head=(x0+x1)*.25,shoe=0,hits=0;
                        for(int y=y1-6;y<=y1;y++)for(int x=0;x<332;x++)if(p[(y*332+x)*4+3]>130){shoe+=(x+.5)*.5;hits++;}
                        if(prev>=0){
                            double d=(y0-prev)*.5;
                            if(n<120)maxDrop=Math.Max(d,maxDrop);
                            else maxRise=Math.Max(-d,maxRise);
                            if(n<=138)maxShift=Math.Max(maxShift,Math.Abs(head-oldX));
                        }
                        prev=y0;oldX=head;
                        if(!left&&(n==67||n==90||n==137||(key=="seat"&&slot==panel+1))){
                            dc.DrawImage(bmp,new Rect(126*slot-20,190*row-92,166,282));
                            slot++;
                        }
                        log.WriteLine("{0},{1},{2},{3},{4},{5:F2},{6},{7:F2},{8},{9:F2}",id,left,n,key,panel,desktopX,y0*.5,head-83,top,shoe/hits-83);
                    }
                    samples++;
                });
                if(up.Count==5)lifts++;
                if(down.Count==5)landings++;
            }
        }
        Save(Render(board,8*126,looks.Length*190,1.3),"floor.png");
        Console.WriteLine("Floor routes {0}, frames {1}, five-panel descents {2}, rises {3}, caption shifts {4}, largest change down {5:F2}, up {6:F2}, sideways {7:F2} DIP",routes,samples,landings,lifts,drifts,maxDrop,maxRise,maxShift);
        if(!baseline)Check(maxDrop<=22&&maxRise<=22&&maxShift<=5&&landings==routes&&lifts==routes&&drifts==0,"floor continuity");
    }
}
