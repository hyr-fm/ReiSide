using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Independently measure the foot in the composite, not the analytic ankle
// coordinate. Add the window position back before comparing sole centroids.
internal static partial class Probe {
    static StreamWriter csv;
    static double worstLock,worstHold;
    static int trials,activeTicks,supportTicks,midstances,pauses,edgeTests;
    sealed class Span {
        public double Min=double.MaxValue,Max=double.MinValue;
        public int Count;
        public double Width {get{return Count<2?0:Max-Min;}}
        public void Include(double x){Min=Math.Min(Min,x);Max=Math.Max(Max,x);Count++;}
    }
    static double Sole(BitmapSource image,double floor,double scale){
        int w=image.PixelWidth,baseLine=(int)Math.Round(floor*scale);
        var buf=new byte[4*w*3];
        image.CopyPixels(new Int32Rect(0,baseLine-3,w,3),buf,w*4,0);
        double mass=0,sum=0;
        for(int i=3;i<buf.Length;i+=4){
            if(buf[i]<60)continue;
            mass+=buf[i];sum+=((i/4)%w+.5)*buf[i];
        }
        if(mass==0)return double.NaN;
        return sum/(mass*scale);
    }
    static void Record(int id,double zoom,int speed,bool left,int seed,int frameMs,bool raster){
        object t=Make("Trail",left?300.0:0.0,0.0,300.0,speed,16.0,zoom,new Random(seed));
        double start=Read<double>(t,"X"),prev=start;
        double dir=left?-1:1;
        Check(Read<bool>(t,"Leftward")==left,"wrong direction");
        int w=(int)Math.Ceiling(120*zoom),h=(int)Math.Ceiling(190*zoom);
        double renderScale=2/zoom;
        string lastKey="",pauseKey="";
        double heldFrom=0,maxHold=0,maxShift=0;
        int held=0,samples=0;
        Set(actor,"Leftward",left);Set(actor,"Zoom",zoom);
        var positions=new Dictionary<string,Span>();
        var keys=new HashSet<string>();
        int tick=0;
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            while(tick<=1500){
                if(tick>0)Call(t,"Step",frameMs*.001);
                double x=Read<double>(t,"X"),turn=Read<double>(t,"Turn"),phase=Read<double>(t,"PhaseDistance");
                string rest=Read<string>(t,"Rest");
                int stopped=Read<int>(t,"Stops");
                Check((x-prev)*dir>=-.0001 && Math.Abs(x-prev)<=frameMs*.001*speed+.0001,"out of bounds");
                double origin=x-w*.5;
                double dpi=zoom<.6?1.5:zoom==1.4?1.25:1;
                double pixel=Math.Round(origin*dpi)/dpi;
                Set(actor,"Turn",turn);Set(actor,"StepsTaken",phase);Set(actor,"Rest",rest);
                if(!baseline){
                    Set(actor,"StepWidth",Read<double>(t,"StepWidth")/zoom);
                    Set(actor,"SectionSteps",Read<int>(t,"SectionSteps"));
                    Set(actor,"FootCorrection",dir*(origin-pixel)/zoom);
                }
                bool moving=turn<0&&rest==null;
                bool pause=rest=="pause";
                if(raster||tick%7==0){
                    actor.InvalidateVisual();actor.Measure(new Size(w,h));actor.Arrange(new Rect(0,0,w,h));actor.UpdateLayout();
                    var bounds=Read<Rect>(actor,"Target");
                    Check(bounds.X>=0 && bounds.Right<=w && bounds.Top>=0 && bounds.Bottom<=h,"clipped actor "+bounds);
                    edgeTests++;
                    if(raster){
                        var frame=Render(actor,w,h,renderScale);
                        string key=Convert.ToBase64String(hash.ComputeHash(Pixels(frame)));
                        if(moving){
                            keys.Add(key);activeTicks++;samples++;
                            if(key!=lastKey){heldFrom=x;lastKey=key;}
                            else if(Math.Abs(x-prev)>.001){held++;maxHold=Math.Max(maxHold,Math.Abs(x-heldFrom));}
                            // Middle portion of a support interval, away from
                            // the adjacent double-support heel/toe handover.
                            double u=phase/24,station=Math.Round(u);
                            if(Math.Abs(station-u)<=.205 && station>=1 && (baseline||station<Read<int>(t,"SectionSteps"))){
                                string contact=stopped+"-"+station;
                                double c=Sole(frame,bounds.Bottom,renderScale);
                                if(!double.IsNaN(c)){
                                    Span group;
                                    if(!positions.TryGetValue(contact,out group))positions[contact]=group=new Span();
                                    group.Include(pixel+c);
                                    supportTicks++;
                                }
                            }
                        }else lastKey="";
                        if(pause){
                            if(pauseKey!="")Check(key==pauseKey,"changed pose mid-pause");
                            else pauses++;
                            pauseKey=key;
                        }else pauseKey="";
                    }
                }
                prev=x;tick++;
                if(Read<bool>(t,"Complete"))break;
            }
        }
        Check(Read<bool>(t,"Complete")&&Math.Abs(Read<double>(t,"Destination")-prev)<.001,"never arrived");
        trials++;
        if(!raster)return;
        foreach(var p in positions.Values)if(p.Count>=3){midstances++;maxShift=Math.Max(maxShift,p.Width);}
        worstLock=Math.Max(worstLock,maxShift);
        worstHold=Math.Max(worstHold,maxHold);
        csv.WriteLine("{0},{1},{2},{3},{4},{5},{6},{7},{8:f4},{9:f4}",id,zoom,speed,left?1:0,tick,samples,keys.Count,held,maxHold,maxShift);
        if(!left&&zoom==1)Console.WriteLine("Look {0}, walking samples {1}, unique rasters {2}, held pose travel {3:F2}, mid-stance spread {4:F2} DIP",id,samples,keys.Count,maxHold,maxShift);
        if(!baseline){
            Check(maxHold<.6,"frozen travelling figure");
            Check(maxShift<.5,"planted foot moved "+maxShift);
        }
    }
    static void Run(){
        using(csv=new StreamWriter("path.csv",false,new UTF8Encoding(true))){
            csv.WriteLine("look,scale,speed,left,ticks,walking,distinct,held_ticks,max_held_travel,midstance_spread");
            foreach(int id in Appearances()){
                actor=(FrameworkElement)Make("Actor");
                Set(actor,"Art",Make("Wardrobe",id));Set(actor,"Pose","walk");
                foreach(bool left in new[]{false,true}){
                    Record(id,1,25,left,1,32,true);
                    foreach(double z in new[]{.4,1.4,2.5})foreach(int speed in new[]{10,25,90})
                        Record(id,z,speed,left,3+id,speed==90?27:40,(id==2||id==22||id==23)&&speed==25);
                }
            }
        }
        Check(midstances>=90&&supportTicks>1000&&pauses>0,"insufficient sole coverage");
        Console.WriteLine("Trips {0}, bounds {1}, moving rasters {2}, stationary rests {3}, support {4} samples in {5} contacts, longest held pose {6:F3}, max support spread {7:F3} DIP",
            trials,edgeTests,activeTicks,pauses,supportTicks,midstances,worstHold,worstLock);
    }
}
