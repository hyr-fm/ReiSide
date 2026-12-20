using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// All calibration is done once on the supplied, unaltered PNG sheets. The
// program only decodes the finished resources. All coordinates below describe
// garment construction, not animation keyframes.
internal sealed class Pixels {
    internal readonly int W,H;
    internal readonly byte[] B;
    public Pixels(int w,int h){W=w;H=h;B=new byte[w*h*4];}
    public int At(int x,int y){return (y*W+x)*4;}
    public Pixels Slice(int l,int t,int w,int h){
        var output=new Pixels(w,h);
        for(int y=0;y<h;y++)Buffer.BlockCopy(B,At(l,t+y),output.B,output.At(0,y),w*4);
        return output;
    }
    public static Pixels Load(string path){
        using(var stream=File.OpenRead(path)){
            var frame=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            var image=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
            var output=new Pixels(image.PixelWidth,image.PixelHeight);
            image.CopyPixels(output.B,output.W*4,0);return output;
        }
    }
    public void Save(string path){
        var frame=BitmapSource.Create(W,H,96,96,PixelFormats.Bgra32,null,B,4*W);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(frame));
        using(var stream=File.Create(path))enc.Save(stream);
    }
    internal static byte Tone(double n){return (byte)Math.Max(0,Math.Min(255,n+.5));}
    internal static double Level(double n){return Math.Min(1,Math.Max(0,n));}
    internal static byte[] Stencil(string outline){
        int w=SideModel.Width,h=SideModel.Height;
        var canvas=new DrawingVisual();
        using(var g=canvas.RenderOpen())g.DrawGeometry(Brushes.White,null,Geometry.Parse(outline));
        var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        image.Render(canvas);byte[] data=new byte[w*h*4];image.CopyPixels(data,4*w,0);
        return data;
    }
    // Match the four cell gutters used by Wardrobe.Sheet, including artwork
    // with an asymmetrical scarf or a hand reaching across a nominal quarter.
    public int[] Divisions(){
        int[] cuts={0,0,0,0,W};int[] cols=new int[W];
        for(int y=0,k=3;y<H;y++)for(int x=0;x<W;x++,k+=4)if(B[k]>72)cols[x]++;
        for(int j=1;j<4;j++){
            int center=W*j/4;double rank=double.MaxValue;
            for(int x=center-W/8;x<center+W/8;x++){
                double cost=Math.Abs(x-center)*.01;
                for(int u=-3;u<=3;u++)cost+=cols[x+u];
                if(cost<rank){rank=cost;cuts[j]=x;}
            }
        }
        return cuts;
    }
    public int[] Silhouette(int left,int right,out int top,out int floor){
        int[] span=new int[H];top=H;floor=0;
        for(int x=left;x<right;x++){
            int count=0;
            for(int y=0;y<H;y++)if(B[At(x,y)+3]>72)count++;
            if(count<3)continue;
            for(int y=0;y<H;y++)if(B[At(x,y)+3]>72){
                span[y]++;top=Math.Min(top,y);floor=Math.Max(floor,y+1);
            }
        }
        return span;
    }
    public static int Seam(int[] span,int t,int ground){
        double scale=(ground-t)/180.0;
        int best=0,score=-1;
        for(int y=(int)(ground-scale*70);y<ground-scale*28;y++){
            int diff=span[y-9]-span[y+8];
            if(diff>score){best=y;score=diff;}
        }
        return best;
    }
    // Recut only the fabric below the cuff. Preserve the skirt edge, original
    // pencil outline and the entire shoe. Sample in premultiplied colour at
    // translucent edges, so a pale or dark background never leaks through.
    public static readonly double[] HemGap={61.5,0,37.7,58.5,60,60};
    static readonly double[] Crown={31.5,30,30.4,30.5,31.5,29.9};
    // A head-sized crop should never inherit the width of the stool. Use
    // only the upper silhouette of unobstructed turns and chair poses.
    public void MatchCrown(int l,int r,int t,int g,int id,double height,bool seated){
        double z=(g-t)/height;
        int lo=r,hi=l;
        for(int y=t+(int)(z*5);y<t+(int)(z*22);y++)
            for(int x=l;x<r;x++)if(B[At(x,y)+3]>90){lo=Math.Min(x,lo);hi=Math.Max(hi,x);}
        double center=(lo+hi)*.5,width=(hi-lo+1)/z;
        if(width<23||width>39)throw new InvalidDataException("Unexpected crown "+id+" "+width);
        double target=Crown[id]+(seated?.6:0);
        double delta=width-target;
        if(Math.Abs(delta)<.87)return;
        double ratio=Math.Max(.88,Math.Min(1.17,(target+Math.Sign(delta)*.55)/width));
        int end=(int)Math.Ceiling(z*42);
        var source=Slice(l,t,r-l,end+2);
        for(int y=0;y<end;y++){
            double v=y/z,fade=Level((42-v)/19);
            double k=1+(ratio-1)*fade*fade*(3-2*fade);
            double sampleY=y/(1+(k-1)*.39);
            int ya=(int)sampleY;
            double by=sampleY-ya;
            for(int x=lo-(int)(9*z);x<=hi+9*z;x++){
                if(x<l+1||x>=r-1)continue;
                // In the hood, absorb more of the correction in the cloth
                // than in the facial features.
                double f=id==4?Level((Math.Abs(x-center)/z-4)/8.5):1;
                double sx=center-l+(x-center)/(1+(k-1)*f);
                if(sx<0||sx>=source.W-1)continue;
                int xa=(int)sx;double bx=sx-xa;
                int a=source.At(xa,ya),b=a+source.W*4,p=At(x,y+t);
                double q0=(1-by)*(1-bx)*source.B[a+3],q1=(1-by)*bx*source.B[a+7];
                double q2=by*(1-bx)*source.B[b+3],q3=by*bx*source.B[b+7];
                double alpha=q0+q1+q2+q3;
                B[p+3]=Tone(alpha);
                if(alpha<.5)continue;
                for(int c=0;c<3;c++)B[p+c]=Tone((source.B[a+c]*q0+source.B[a+c+4]*q1+
                    source.B[b+c]*q2+source.B[b+c+4]*q3)/alpha);
            }
        }
    }
    public void Fit(int left,int right,int top,int floor,int id,int seam){
        if(id==1)return;
        double scale=(floor-top)/180.0;
        int target=(int)Math.Round(floor-HemGap[id]*scale);
        int delta=target-seam;
        if(Math.Abs(delta)<4)return;
        int start=(int)Math.Round(top+(id==2?108:97)*scale);
        int end=(int)Math.Round(floor-(id==2?22:28)*scale);
        int edge=(int)Math.Round(4*scale);
        if(target<=start+edge||target+edge>=end||seam<=start+edge||seam+edge>=end)
            throw new InvalidDataException("Garment bounds "+id+" / "+seam);
        var cells=Slice(left,start,right-left,end-start+2);
        for(int y=start;y<end;y++){
            double shift=delta;
            if(y<target-edge)shift*=Level((double)(y-start)/(target-edge-start));
            if(y>target+edge)shift*=Level((double)(end-y)/(end-target-edge));
            double sy=y-start-shift;int a=(int)Math.Floor(sy);
            double q=sy-a;
            for(int x=left,p=At(left,y),k=cells.At(0,a);x<right;x++,p+=4,k+=4){
                int b=k+cells.W*4;
                double k0=cells.B[k+3]*(1-q),k1=cells.B[b+3]*q,alpha=k0+k1;
                B[p+3]=Tone(alpha);
                if(alpha<=.5)continue;
                for(int c=0;c<3;c++)B[p+c]=Tone((cells.B[k+c]*k0+cells.B[b+c]*k1)/alpha);
            }
        }
    }
    // Slopes are measured independently for hair, uniform, wool, stockings
    // and footwear. A global contrast filter changes skin and eye colour.
    public void Balance(int id, string series,int l,int r,int t,int g){
        bool tSet=series=="t",nSet=series=="n",passing=series=="a";
        bool side=series=="aside", travel=tSet||nSet||passing;
        for(int y=0;y<H;y++){
            double v=(double)(y-t)/(g-t);
            for(int x=l,p=At(l,y);x<r;x++,p+=4){
                if(B[p+3]<5){B[p+3]=0;continue;}
                int red=B[p+2],green=B[p+1],blue=B[p];
                double dr=0,dg=0,db=0;
                if(v<.235 && blue>red+5 && blue>=green){
                    double amt=Level((blue-red-4)/13.0)*Level((red-48)/56.0);
                    if(travel||side){
                        double k=(id==0?9:id==5?6:12)*amt;
                        dr-=k;dg-=k*.43;db+=amt*1.7;
                    }
                }
                if(id==0 && v>.172 && blue>red+5){
                    if(v<.79){
                        double k=Level((blue-red-5)/13.0)*Level((green-38)/57.0);
                        dr-=k*(tSet?16:nSet?21:passing?25:side?7:0);
                        dg-=k*(tSet?9:nSet?13:passing?18:side?3:0);
                        db-=k*(tSet?0:nSet?4:passing?8:0);
                    }else {
                        double k=Level((180-green)/47.0)*Level((green-23)/48.0);
                        double d=passing?46:tSet||nSet?34:side?16:0;
                        dr-=k*d;dg-=k*d;db-=k*(d+1);
                    }
                }else if(id==1&&v>.164&&red>110&&Math.Abs(blue-green)<23&&red-green<33){
                    double k=Level((red-110)/55.0);
                    dr-=k*(passing?5:travel?1:0);
                    dg+=k*(passing?1:travel?4:0);
                    db+=k*(passing?5:travel?10:0);
                }else if(id==2&&v>.19&&v<.81&&green>blue+5&&red-green<17&&green<198){
                    double k=Level((17-red+green)/8.0)*Level((green-blue-5)/8.0)*Level((green-43)/45.0);
                    double d=tSet?36:nSet?31:passing?26:side?21:0;
                    dr-=k*d;dg-=k*d*.84;db-=k*d*.78;
                }else if(id==3&&v>.17&&green<175&&blue<186){
                    double k=Level((174-green)/29.0)*Level((green-24)/39.0);
                    double coat=tSet?29:nSet?20:passing?20:side?10:0;
                    double tights=passing?40:tSet?46:nSet?37:side?24:0;
                    double d=coat+(tights-coat)*Level((v-.69)/.07);
                    dr-=k*d;dg-=k*d*.83;db-=k*d*.71;
                }else if(id>=4){
                    if(v>.685&&green<165&&red-green>5){
                        double k=Level((red-green-5)/12.0)*Level((green-24)/35.0);
                        double d=passing?(id==4?53:45):travel?(nSet?42:36):side?24:0;
                        dr-=d*k;dg-=d*k;db-=d*k*.92;
                    }else if(red-green>4&&red-green<38&&blue>125&&blue<230&&red>177){
                        double k=Level((blue-125)/45.0)*Level((230-blue)/25.0);
                        if(travel&&id==4){dr+=k*3;dg+=k*2;db-=k*2;}
                        if(travel&&id==5){dg-=k*2;db-=k*5;}
                    }
                }
                B[p+2]=Tone(red+dr);B[p+1]=Tone(green+dg);B[p]=Tone(blue+db);
            }
        }
    }

    // Restore the line work softened by the source walk sheets and by
    // registration. Measure local luminance against two pencil widths. Limit
    // enhancement to the inside of opaque regions and taper it near ink edges.
    double Luma(int i){return (B[i]+5*B[i+1]+2*B[i+2])*.125;}
    double Sample(int i,double center){return B[i+3]>202?Luma(i):center;}
    public void Ink(int id,string series,int l,int r,int t,int g){
        bool travel=series=="t"||series=="n",aside=series=="aside";
        if(!travel&&!aside&&series!="a")return;
        double[] red={6,2,-5,3,-19,-1},green={7,4,-4,3,-18,-2},blue={10,13,2,5,-12,-1};
        double[] midpoint={162,159,166,165,161,162};
        var src=Slice(l,0,r-l,H);
        int stride=src.W*4;
        for(int y=Math.Max(2,t);y<Math.Min(g,H-2);y++){
            double v=(y-t)*180.0/(g-t);
            for(int x=2,p=src.At(2,y);x<src.W-2;x++,p+=4){
                if(src.B[p+3]<155)continue;
                int a=At(l+x,y);
                double b=src.B[p],q=src.B[p+1],rr=src.B[p+2];
                double hair=Level((b-rr-4)/12.0)*Level((b-q)/8.0)*Level((33-v)/4);
                double y0=src.Luma(p);
                double m1=(src.Sample(p-4,y0)+src.Sample(p+4,y0)+src.Sample(p+stride,y0)+src.Sample(p-stride,y0))*.25;
                double m2=(src.Sample(p-8,y0)+src.Sample(p+8,y0)+src.Sample(p+stride*2,y0)+src.Sample(p-stride*2,y0))*.25;
                double residual=y0-.63*m1-.37*m2;
                double strength=aside?.31:series=="a"?.25:.59;
                if(v<31)strength+=(aside?.22:.42)*(.38+.62*hair);
                double detail=residual*strength/(1+Math.Abs(residual)/30);
                double by=hair*Level((y0-55)/36);
                double lift=by*(y0-midpoint[id])*(id==4?.245:.122);
                if(aside)lift=by*(y0-158)*.068;
                double dr=by*(aside?(id==0||id==3?10:id==4?-2:0):red[id]);
                double dg=by*(aside?(id==0||id==3?7:id==4?-3:0):green[id]);
                double db=by*(aside?(id==0||id==3?6:id==4?-3:0):blue[id]);
                if(id==0&&travel&&v>37&&v<123&&b>rr+13){
                    double k=Level((b-rr-13)/24.0)*Level((q-46)/42.0);
                    dr-=k*6;dg-=k*4;db-=k;
                }
                B[a]=Tone(b+db+detail+lift);B[a+1]=Tone(q+dg+detail+lift);B[a+2]=Tone(rr+dr+detail+lift);
            }
        }
    }

    // The lowered hood portrait has extra space above the hair and a smaller
    // crown than its reading pose. Keep the collar fixed, and use the same
    // transform on the original eye landmarks in Eyes.Draw.
    public void CoatPortrait(bool hood){
        if(!hood){
            var src=Slice(0,0,W,370);
            for(int y=0;y<357;y++){
                double f=Level((357-y)/122.0);f=f*f*(3-2*f);
                double sy=SideModel.EyeY+(y-SideModel.EyeY)/(1+(SideModel.HeadY-1)*f);
                int v=(int)sy;
                for(int x=0;x<W;x++){
                    double sx=SideModel.EyeX+(x-SideModel.EyeX)/(1+(SideModel.HeadX-1)*f);
                    int u=(int)sx;
                    if(u<0||u>=W-1)continue;
                    double bx=sx-u,by=sy-v;
                    int p=src.At(u,v),q=p+W*4,d=At(x,y);
                    double a0=(1-bx)*(1-by)*src.B[p+3],a1=bx*(1-by)*src.B[p+7];
                    double a2=(1-bx)*by*src.B[q+3],a3=bx*by*src.B[q+7];
                    double alpha=a0+a1+a2+a3;B[d+3]=Tone(alpha);
                    if(alpha<.5)continue;
                    for(int c=0;c<3;c++)B[d+c]=Tone((src.B[p+c]*a0+src.B[p+4+c]*a1+src.B[q+c]*a2+src.B[q+c+4]*a3)/alpha);
                }
            }
            return;
        }
        // Balance the violet cast in the coat shadows with the natural linen
        // in the matching book and desk views. Keep hands, stitching and eyes.
        for(int y=0,p=0;y<H;y++)for(int x=0;x<W;x++,p+=4){
            if(B[p+3]<4)continue;
            double red=B[p+2],green=B[p+1],blue=B[p];
            double hair=Level((blue-red-8)/25.0)*Level((340-y)/32.0);
            if(hair>0&&x>313&&x<560){
                B[p+2]=Tone(red+hair*11);B[p+1]=Tone(green+hair*7);B[p]=Tone(blue+hair*4);continue;
            }
            double weight=Level((green-103)/70)*Level((blue-94)/62)*Level((red-134)/45)*Level((48-red+green)/21.0);
            double shadow=Level((blue-red+21)/35.0),high=Level((green-210)/32);
            B[p+2]=Tone(red+weight*(shadow*16-high*12));
            B[p+1]=Tone(green+weight*(shadow*5-3-high*9));
            B[p]=Tone(blue+weight*(-shadow*12+2-high*6));
        }
    }
}
