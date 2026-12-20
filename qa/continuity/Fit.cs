using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Compare fixed-size captures at the same scale. Hair samples exclude skin,
// the eye, the outside contour and the white hair clip. Local contrast is
// descriptive only: a shadowed fringe should not be forced to match a crown.
internal static partial class Probe {
    const int zoom=4,w=120*zoom,h=215*zoom;
    static StreamWriter csv;
    static double Light(byte[] a,int p){return .3*a[p+2]+.575*a[p+1]+.125*a[p];}
    static string Measure(int id,string pose,BitmapSource image){
        byte[] a=Pixels(image);
        int top=h,last=0;
        int count=0,edges=0,fabric=0,min=w,max=0;
        double r=0,g=0,b=0,noise=0,gv=0,fr=0,fg=0,fb=0,level=0,sq=0,fine=0;
        for(int y=0,p=0;y<h;y++)for(int x=0;x<w;x++,p+=4){
            if(a[p+3]<124)continue;
            top=Math.Min(top,y);last=Math.Max(last,y);
            double yy=(y-top)/(double)zoom;
            if(yy>=5&&yy<22){min=Math.Min(x,min);max=Math.Max(x,max);}
            if(a[p+3]<225||x<1||y<1||x>=w-1||y>=h-1)continue;
            int red=a[p+2],green=a[p+1],blue=a[p];
            double k=Light(a,p),nx=Light(a,p+4),px=Light(a,p-4),ny=Light(a,p+w*4),py=Light(a,p-w*4);
            if(yy<30&&blue-red>14&&blue>green&&green>=red-8&&red>=65&&green<220){
                r+=red;g+=green;b+=blue;count++;level+=k;sq+=k*k;
                if(a[p-1]>230&&a[p+7]>230&&a[p-4*w+3]>230&&a[p+4*w+3]>230){
                    noise+=Math.Abs(k-(px+nx+py+ny)/4);
                    gv+=Math.Abs(px-nx)+Math.Abs(py-ny);edges++;
                }
            }
            if(yy>77&&yy<115&&(id==0?blue>red+10:id==1?blue>147:id==2?green>blue+6&&red-green<13&&green<170:id==3?green<140:blue>136&&red>175&&red-green>4)){
                fr+=red;fg+=green;fb+=blue;fabric++;
                if(a[p-1]>230&&a[p+7]>230&&a[p-4*w+3]>230&&a[p+4*w+3]>230)fine+=Math.Abs(k-(px+nx+py+ny)/4);
            }
        }
        Check(count>0&&edges>0&&min<max,"no crown "+pose);
        double crown=(max-min+1)/(double)zoom;
        var line=String.Format("{0},{1},{2:F1},{3:F1},{4:F0},{5:F0},{6:F0},{7:F1},{8:F2},{9:F2},{10:F0},{11:F0},{12:F0},{13:F2}",id,pose,(last-top+1)/(double)zoom,crown,r/count,g/count,b/count,Math.Sqrt(Math.Max(0,sq/count-level*level/count/count)),noise/edges,gv/edges*.5,fr/fabric,fg/fabric,fb/fabric,fine/fabric);
        csv.WriteLine(line);return line;
    }
    static void Run(){
        using(csv=new StreamWriter("fit.csv",false,new UTF8Encoding(true))){
            csv.WriteLine("look,pose,height,crown,hair_r,hair_g,hair_b,contrast,detail,gradient,fabric_r,fabric_g,fabric_b,fine");
            foreach(int id in new[]{0,1,2,3,4,5}){
                actor=(FrameworkElement)Make("Actor");Set(actor,"Art",Make("Wardrobe",id));Set(actor,"Age",1.0);
                var strips=new DrawingVisual();
                using(var dc=strips.RenderOpen()){
                    int i=0;
                    foreach(string pose in new[]{"stand","walk","turn","aside","desk","read","wave","knees","seat","eat","hair","listen","tilt","look","smile"}){
                        Set(actor,"Pose",pose=="turn"?"walk":pose=="seat"?"read":pose);
                        Set(actor,"Transition",pose=="seat"?1:-1);Set(actor,"Turn",pose=="turn"?.5:-1.0);Set(actor,"StepsTaken",12.0);
                        actor.Measure(new Size(w/zoom,h/zoom));actor.Arrange(new Rect(0,0,w/zoom,h/zoom));actor.InvalidateVisual();actor.UpdateLayout();
                        var img=Render(actor,w/zoom,h/zoom,zoom);string line=Measure(id,pose,img);
                        if(i<6)Console.WriteLine(line);
                        var box=Read<Rect>(actor,"Target");
                        var target=new Rect((i%5)*220,(i/5)*198,219,197);
                        dc.DrawRectangle(i%2==0?Brushes.AliceBlue:Brushes.DarkSlateGray,null,target);
                        dc.PushClip(new RectangleGeometry(target));
                        double x=110-240+(pose=="desk"?33:pose=="knees"?51:pose=="seat"?31:0);
                        dc.DrawImage(img,new Rect(target.X+x,target.Y+12-box.Top*zoom,w,h));dc.Pop();i++;
                    }
                }
                Save(Render(strips,1100,594),"detail"+id+".png");
                var turns=new DrawingVisual();
                using(var dc=turns.RenderOpen()){
                    Set(actor,"Pose","walk");
                    for(int j=0;j<9;j++){
                        Set(actor,"Turn",(j+.5)/9.0);
                        actor.InvalidateVisual();actor.UpdateLayout();
                        var img=Render(actor,w/zoom,h/zoom,zoom);
                        var dest=new Rect(j*160,0,159,166);
                        dc.DrawRectangle(j%2==0?Brushes.AliceBlue:Brushes.DarkSlateGray,null,dest);
                        dc.PushClip(new RectangleGeometry(dest));
                        dc.DrawImage(img,new Rect(j*160-160,8-32*zoom,w,h));dc.Pop();
                    }
                }
                Save(Render(turns,1440,166),"turns"+id+".png");
            }
        }
    }
}
