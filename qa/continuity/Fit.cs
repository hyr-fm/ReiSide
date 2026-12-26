using System;
using System.Collections.Generic;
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
    // Use the same ground line and zoom as the reading pose. In particular
    // don't scale each face to fill a thumbnail before comparing head sizes.
    static void Seated(object art){
        var still=Read<Array>(art,"Still");
        var events=Read<Array>(art,"Action");
        var frames=new object[]{still.GetValue(3),Call(art,"React",0),Call(art,"React",1),
            Call(art,"React",2),Call(art,"React",3),events.GetValue(2),
            Call(art,"Tilt",0d),Call(art,"Tilt",.15),Call(art,"Tilt",.33),Call(art,"Tilt",1d),
            events.GetValue(3),Call(art,"React",8),Call(art,"React",9),Call(art,"React",10),Call(art,"React",11)};
        var board=new DrawingVisual();
        double reference=0,largest=0;
        using(var dc=board.RenderOpen()){
            for(int i=0;i<frames.Length;i++){
                var frame=frames[i];
                var bitmap=Read<BitmapSource>(frame,"Image");
                double width=Read<double>(frame,"Width"),height=Read<double>(frame,"Height");
                var cell=new Rect(i%5*80,i/5*154,80,154);
                dc.DrawRectangle(i%2==0?Brushes.AliceBlue:Brushes.DarkSlateGray,null,cell);
                dc.DrawImage(bitmap,new Rect(cell.Left+(80-width)/2,cell.Bottom-5-height,width,height));
                int rows=(int)(bitmap.PixelHeight*20/height),stride=bitmap.PixelWidth*4;
                var pixels=new byte[rows*stride];
                new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0).CopyPixels(
                    new Int32Rect(0,0,bitmap.PixelWidth,rows),pixels,stride,0);
                int l=bitmap.PixelWidth,r=0;
                for(int p=3;p<pixels.Length;p+=4)if(pixels[p]>127){
                    int x=p/4%bitmap.PixelWidth;
                    l=Math.Min(l,x);r=Math.Max(r,x);
                }
                double crown=(r-l+1)*width/bitmap.PixelWidth;
                if(i==0)reference=crown;
                double difference=Math.Abs(crown-reference);
                Check(difference<2,"seated head scale at frame "+i+": "+crown+" vs "+reference);
                largest=Math.Max(largest,difference);
            }
        }
        Save(Render(board,400,462,3),"seated22.png");
        Console.WriteLine("{0} seated frames, reading width {1:F2} DIP, largest difference {2:F2} DIP",frames.Length,reference,largest);
    }
    // Trace the blue crown rather than the entire silhouette. Sleeves can
    // reach above the hair during a stretch and across it during a wave.
    static double Proportion(object frame,string name,StreamWriter log){
        var b=new FormatConvertedBitmap(Read<BitmapSource>(frame,"Image"),PixelFormats.Bgra32,null,0);
        int width=b.PixelWidth,height=b.PixelHeight;
        double scale=height/Read<double>(frame,"Height");
        var pixels=new byte[width*height*4];b.CopyPixels(pixels,width*4,0);
        int crown=height,ends=height,left=width,right=0,shoulder=0,boot=height,shaft=0;
        for(int y=0,p=0;y<height;y++){
            int hair=0,leather=0,lo=width,hi=0,span=0;
            for(int x=0;x<width;x++,p+=4){
                if(pixels[p+3]<155)continue;
                int blue=pixels[p],green=pixels[p+1],red=pixels[p+2];
                span++;
                if(blue>red+12&&blue>green+5&&red>62&&green>red-10){
                    hair++;lo=Math.Min(lo,x);hi=Math.Max(hi,x);
                }
                if(red<120&&green<105&&blue>green&&red-green<17)leather++;
            }
            // Ignore blue props below the face, such as the cup and book.
            if(hair>3*scale&&y<ends+scale){
                crown=Math.Min(crown,y);ends=y+1;
                if(y<crown+21*scale){left=Math.Min(left,lo);right=Math.Max(right,hi);}
            }
            if(y>=crown+38*scale&&y<crown+45*scale)shoulder=Math.Max(shoulder,span);
            // A thin shadow below the stool can look like the top of a boot.
            shaft=y>height-55*scale&&leather>=7*scale?shaft+1:0;
            if(shaft>=2.5*scale)boot=Math.Min(boot,y-shaft+1);
        }
        double size=(right-left+1)/scale,hairHeight=(ends-crown)/scale,bootHeight=(height-boot)/scale;
        log.WriteLine("{0},{1:F2},{2:F2},{3:F2},{4:F2},{5:F2}",name,height/scale,size,hairHeight,shoulder/scale,bootHeight);
        // A bent knee shortens the projected boot and a hand can hide a
        // patch of hair. Keep the narrower upright limits for standing frames.
        bool upright=height/scale>=179;
        Check(size>=(upright?27:25.5)&&size<=31.5,name+" crown width "+size);
        Check(hairHeight>=(upright?24:19)&&hairHeight<=31.5,name+" visible hair height "+hairHeight);
        Check(bootHeight>=(upright?38:26)&&bootHeight<=47,name+" visible boot height "+bootHeight);
        return size;
    }
    static void Proportions(object art){
        var frames=new List<object>();var names=new List<string>();
        Action<string,object> add=(name,frame)=>{names.Add(name);frames.Add(frame);};
        foreach(string set in new[]{"Still","Action","Sit"}){
            int i=0;
            foreach(object f in Read<Array>(art,set))add(set+(i++),f);
        }
        for(int i=0;i<4;i++)add("React"+i,Call(art,"React",i));
        var floor=Read<Array>(art,"Floor");
        for(int i=0;i<floor.Length;i++)add("Floor"+i,floor.GetValue(i));
        for(int i=4;i<12;i++)add("React"+i,Call(art,"React",i));
        foreach(string pose in new[]{"Tilt","Aside"}){
            int i=0;
            foreach(double age in new[]{.05,.19,.36,.9})add(pose+(i++),Call(art,pose,age));
        }
        var steps=Read<object>(art,"Steps");
        for(int i=0;i<8;i++)add("Turn"+i,Call(steps,"Turn",(i+.5)/9.0));
        Check(frames.Count==45,"incomplete outfit");
        var sheet=new DrawingVisual();
        double min=100,max=0;
        using(var log=new StreamWriter("proportions22.csv"))
        using(var dc=sheet.RenderOpen()){
            log.WriteLine("frame,height,crown,hair_height,upper_body_span,visible_boot_height");
            for(int i=0;i<frames.Count;i++){
                var f=frames[i];
                double size=Proportion(f,names[i],log);
                min=Math.Min(min,size);max=Math.Max(max,size);
                int slot=i<21?i:i+3,col=slot%8,row=slot/8;
                var cell=new Rect(col*96,row*192+(row==0?0:24),96,row==0?216:192);
                dc.DrawRectangle((col+row)%2==0?Brushes.AliceBlue:Brushes.DarkSlateGray,null,cell);
                double fw=Read<double>(f,"Width"),fh=Read<double>(f,"Height");
                dc.DrawImage(Read<BitmapSource>(f,"Image"),new Rect(cell.Left+(96-fw)/2,cell.Bottom-fh-4,fw,fh));
            }
            var walking=(FrameworkElement)Make("Actor");
            Set(walking,"Art",art);Set(walking,"Pose","walk");
            for(int i=0;i<3;i++){
                Set(walking,"StepsTaken",6d+12*i);
                walking.Measure(new Size(96,192));walking.Arrange(new Rect(0,0,96,192));
                walking.InvalidateVisual();walking.UpdateLayout();
                var cell=new Rect((5+i)*96,408,96,192);
                dc.DrawRectangle(i%2==0?Brushes.DarkSlateGray:Brushes.AliceBlue,null,cell);
                dc.DrawImage(Render(walking,96,192,2),cell);
            }
        }
        Save(Render(sheet,768,1176,2),"proportions22.png");
        Console.WriteLine("45 outfit frames, projected crown range {0:F2} to {1:F2} DIP",min,max);
    }
    static void Run(){
        using(csv=new StreamWriter("fit.csv",false,new UTF8Encoding(true))){
            csv.WriteLine("look,pose,height,crown,hair_r,hair_g,hair_b,contrast,detail,gradient,fabric_r,fabric_g,fabric_b,fine");
            foreach(int id in Appearances()){
                actor=(FrameworkElement)Make("Actor");Set(actor,"Art",Make("Wardrobe",id));Set(actor,"Age",1.0);
                if(id==22){
                    var art=Read<object>(actor,"Art");
                    Seated(art);Proportions(art);
                }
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
