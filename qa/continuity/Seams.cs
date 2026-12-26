using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Flood-fill opaque islands. Check for floating hands, disconnected shoes
// and leg gaps, especially when a small pet has to take a long step.
internal static partial class Probe {
    static int[] queue;
    static int[] edges;
    static int detached;
    static int LargestIsland(BitmapSource bitmap){
        int width=bitmap.PixelWidth;
        byte[] pixels=Pixels(bitmap);
        if(queue==null||queue.Length<pixels.Length/4)queue=new int[pixels.Length/4];
        edges=new[]{-width-1,-width,-width+1,-1,1,width-1,width,width+1};
        int biggest=0,second=0;
        for(int seed=0;seed<pixels.Length/4;seed++){
            if(pixels[4*seed+3]<100)continue;
            queue[0]=seed;pixels[4*seed+3]=0;
            int size=1;
            for(int j=0;j<size;j++){
                int i=queue[j];
                foreach(int d in edges){
                    int p=i+d;if(p<0||p>=pixels.Length/4||pixels[4*p+3]<100)continue;
                    pixels[4*p+3]=0;queue[size++]=p;
                }
            }
            if(size>biggest){second=biggest;biggest=size;}
            else if(size>second)second=size;
        }
        Check(biggest>3000,"missing figure");
        return second;
    }
    static void Blink(int id){
        var grid=new DrawingVisual();
        using(var dc=grid.RenderOpen()){
            int col=0;
            foreach(double k in new[]{0.0,.45,1.0,.21}){
                Set(actor,"Pose","stand");Set(actor,"Blink",k);Set(actor,"Zoom",1.0);
                actor.Measure(new Size(124,212));actor.Arrange(new Rect(0,0,124,212));
                actor.InvalidateVisual();actor.UpdateLayout();
                var pic=Render(actor,124,212,5);
                var r=new Rect(col*216,0,215,201);
                dc.DrawRectangle(Brushes.AliceBlue,null,r);dc.PushClip(new RectangleGeometry(r));
                double zoom=id==23?2.4:5;
                dc.DrawImage(pic,new Rect(r.Left+108-62*zoom,9-29*zoom,124*zoom,212*zoom));dc.Pop();col++;
            }
        }
        Save(Render(grid,864,202),"eyes"+id+".png");
    }
    // The irises are a tiny fraction of the palette. Check the actual
    // rendered colours and eyelid coverage, including the tilted faces.
    static void CheckEyes(){
        var sheet=new DrawingVisual();
        var poses=new[]{"stand","desk","knees","read"};
        var eyes=new[]{
            new[]{new Point(187,114),new Point(226,99)},
            new[]{new Point(581,277),new Point(614,262)},
            new[]{new Point(1105,432)},
            new[]{new Point(1510,204),new Point(1551,192)}
        };
        var still=Read<Array>(Read<object>(actor,"Art"),"Still");
        const int zoom=7,cell=232;
        using(var dc=sheet.RenderOpen()){
            for(int i=0;i<poses.Length;i++){
                Set(actor,"Pose",poses[i]);
                var crop=Read<Rect>(still.GetValue(i),"Source");
                for(int j=0;j<5;j++){
                    Set(actor,"Blink",j==2?.48:j==3?1d:0d);
                    Set(actor,"LookX",j==1?.86:j==4?-.86:0d);
                    actor.InvalidateVisual();actor.UpdateLayout();
                    var pic=Render(actor,124,212,zoom);
                    var dest=Read<Rect>(actor,"Target");
                    double x=0,y=0;
                    foreach(var eye in eyes[i]){
                        double cx=zoom*(dest.X+(eye.X-crop.X)*dest.Width/crop.Width);
                        double cy=zoom*(dest.Y+(eye.Y-crop.Y)*dest.Height/crop.Height);
                        x+=cx/eyes[i].Length;y+=cy/eyes[i].Length;
                        if(j!=0&&j!=3)continue;
                        var pixels=new byte[16*16*4];
                        pic.CopyPixels(new Int32Rect((int)cx-8,(int)cy-8,16,16),pixels,64,0);
                        int red=0;
                        for(int k=0;k<pixels.Length;k+=4){
                            int r=pixels[k+2],g=pixels[k+1],b=pixels[k];
                            if(r>g+50&&g<130&&b>g-14)red++;
                        }
                        Check(j==0?red>=4:red<3,poses[i]+" iris "+eye+" phase "+j+" red "+red);
                    }
                    var box=new Rect(j*cell,i*cell,cell,cell);
                    dc.DrawRectangle((i+j)%2==0?Brushes.AliceBlue:Brushes.DarkSlateGray,null,box);
                    dc.PushClip(new RectangleGeometry(box));
                    dc.DrawImage(pic,new Rect(box.Left+cell/2-x,box.Top+cell*.64-y,pic.PixelWidth,pic.PixelHeight));
                    dc.Pop();
                }
            }
        }
        Save(Render(sheet,5*cell,4*cell),"mceva-eyes.png");
        Set(actor,"LookX",0d);
    }
    static void Run(){
        int frames=0,fail=0;
        foreach(int id in Appearances()){
            actor=(FrameworkElement)Make("Actor");Set(actor,"Art",Make("Wardrobe",id));
            Blink(id);
            if(id==22)CheckEyes();
            Set(actor,"Pose","walk");Set(actor,"SectionSteps",4);Set(actor,"Blink",0.0);
            double max=0;
            foreach(double z in new[]{.4,1.0,2.5}){
                double width=24*Math.Max(.74,Math.Min(1.4,Math.Sqrt(z)))/z;
                Set(actor,"StepWidth",width);
                for(int j=0;j<=64;j++){
                    double dist=j*1.5;
                    Set(actor,"StepsTaken",dist);Set(actor,"FootCorrection",.49*Math.Sin(j)/z);
                    Set(actor,"Leftward",j%2==0);
                    actor.InvalidateVisual();actor.UpdateLayout();
                    var image=Render(actor,124,212,3);
                    int island=LargestIsland(image);
                    max=Math.Max(island,max);frames++;
                    if(island>9){
                        fail++;
                        if(island>detached){Save(image,"island"+id+".png");detached=island;}
                    }
                }
            }
            Console.WriteLine("Look {0}, maximum separate island {1} samples at 3x",id,max);
        }
        Console.WriteLine("Frames {0}, detachment over a square DIP in {1} frames",frames,fail);
        Check(fail==0,"separated limb");
    }
}
