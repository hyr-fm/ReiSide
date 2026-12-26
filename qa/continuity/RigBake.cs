using System;
using System.IO;
using System.Windows;
using System.Windows.Media;

internal static class RigBake {
    const int W=SideModel.Width,H=SideModel.Height;
    const string PathRoot="art/continuity/";
    // Hand-traced component boundaries in the side-on t1 drawings. Only these
    // existing garment and limb pixels are used. The head stays with the torso.
    static readonly string[] Sleeve={
        "M82,276 C79,229 112,212 136,244 Q153,265 150,294 L155,331 Q153,340 134,340 L134,357 Q142,388 140,420 L145,469 Q156,491 149,522 L138,535 Q126,536 114,521 L116,479 117,467 111,429 Q98,393 101,361 L100,340 84,337 87,295Z",
        "M74,248 Q77,211 103,213 L120,220 128,228 130,239 Q133,245 123,271 L116,313 Q115,355 125,410 L129,433 Q140,447 130,459 Q142,478 136,500 Q134,513 119,519 L104,507 104,479 106,460 Q95,459 100,439 Q98,408 86,372 L84,330 77,289Z",
        "M72,282 Q74,219 104,207 Q141,209 136,283 Q123,337 142,382 Q162,396 144,435 L148,461 143,464 Q156,482 151,514 L137,530 119,521 114,511 113,491 114,469 108,468 101,440 Q73,433 76,409 L70,386 78,364Z",
        "M79,269 Q85,205 126,218 Q151,226 150,263 L144,317 Q146,382 153,419 L158,450 155,453 158,472 149,475 Q161,500 155,525 L143,538 Q131,538 121,524 L119,493 120,479 103,479 98,459 90,390 85,328Z",
        "M80,265 Q80,234 102,228 Q135,220 142,265 Q144,292 139,341 L148,416 151,445 151,461 142,462 Q155,484 148,505 L138,515 Q125,516 116,504 L114,484 116,466 100,467 91,401 83,346Z",
        "M80,264 Q81,230 104,226 Q135,220 144,264 L140,335 146,421 147,461 140,464 Q153,485 145,504 L134,517 Q121,517 111,503 L109,467 96,468 88,397 81,339Z"
    };
    static readonly string[] Torso={
        "M0,0H260V607L243,610 Q225,630 174,633 L170,640 Q145,646 113,640 L82,637 82,633 Q55,635 40,628 L39,625 Q23,622 0,612Z",
        "M0,0H260V396L161,400 Q154,429 110,424 Q65,417 54,406 H0Z",
        "M0,0H260V610 Q231,632 204,631 L201,639 184,637 180,643 153,647 127,644 118,646 90,645 70,641 69,637 47,635 43,629 19,626 0,611Z",
        "M0,0H260V611 L243,617 208,631 190,633 180,639 Q129,645 87,640 L51,633 15,622 0,610Z",
        "M0,0H260V590 L229,607 192,613 Q162,621 107,616 L70,613 25,600 0,592Z",
        "M0,0H260V588 L219,602 185,612 Q159,620 123,616 L80,614 26,602 0,589Z"
    };
    static Pixels Mask(Pixels src,byte[] alpha){
        var layer=src.Slice(0,0,W,H);
        for(int p=3;p<layer.B.Length;p+=4){
            layer.B[p]=(byte)((layer.B[p]*alpha[p]+127)/255);
            if(layer.B[p]==0)layer.B[p-1]=layer.B[p-2]=layer.B[p-3]=0;
        }
        return layer;
    }
    static int Loop(int x,int width){
        int n=Math.Abs(x)%(2*width);
        return n>=width?2*width-1-n:n;
    }
    static void Lining(Pixels src,Pixels trunk,byte[] sleeve,int id){
        // Sample fabric swatches away from fasteners, pockets and fingers.
        // Carry the same fold direction through the area hidden by the arm.
        byte[] stripe=id==1?Pixels.Stencil("M81,254 Q93,227 128,229 C129,280 98,348 86,380 Q79,349 81,254Z M87,381 Q85,415 139,459 L144,484 Q72,434 78,394Z M58,420 Q66,452 128,510 L133,536 Q69,475 61,446Z"):null;
        int[] l=new int[H],r=new int[H];
        for(int y=186;y<=558;y++){
            l[y]=W;r[y]=0;
            for(int x=0;x<W;x++)if(sleeve[src.At(x,y)+3]>0){
                for(int q=y-1;q<=y+6;q++){
                    l[q]=Math.Min(l[q],x-4);r[q]=Math.Max(r[q],x+6);
                }
            }
        }
        int[] fingers={522,507,514,526,509,507};
        for(int y=195;y<=553;y++){
            if(y>fingers[id]&&y<fingers[id]+23){
                l[y]=id==1?99:106;r[y]=id==1?146:162;
            }
            if(l[y]>=r[y])continue;
            if(id==1 && y>=372&&y<=544){
                l[y]=57;r[y]=y<483?150:144;
            }
            if(id==3 && y<390)l[y]=Math.Max(l[y],76);
            if(id==2&&y>489){l[y]=Math.Min(l[y],112);r[y]=Math.Max(r[y],156);}
            if(y>494&&id>=3){l[y]=Math.Min(l[y],111);r[y]=Math.Max(r[y],150);}
            for(int x=l[y];x<=r[y];x++){
                int p=src.At(x,y);
                if(src.B[p+3]<90)continue;
                int a=0,b=0;
                double u=Pixels.Level((double)(x-l[y])/(r[y]-l[y]));
                double shade=1-.056*Math.Sin(u*Math.PI);
                if(id==0){
                    if(y>=356){
                        b=549+Loop(y-519,42);
                        a=(int)(131+(x-131)*(b-100.0)/(y-100.0));
                    }else if(y>=342){a=141+Loop(x,13);b=y;}
                    else {a=97+Loop(x+24,13);b=546+Loop(y,35);}
                }else if(id==1){
                    a=92+Loop(x-10,30);b=545+Loop(y,29);
                    shade*=1-.54*stripe[p+3]/255.0;
                }else if(id==2){
                    if(y<=461){a=98+Loop(x,19);b=269+Loop(y,49);}
                    else if(y<=489){a=79+Loop(x,22);b=y;}
                    else {a=x;b=547+Loop(y-479,43);}
                }else if(id==3){
                    a=88+Loop(x,62);b=544+Loop(y,48);
                }else {
                    a=67+Loop(x,38);b=531+Loop(y,43);
                }
                int q=src.At(a,b);
                if(src.B[q+3]<190)continue;
                // Seam allowance falls behind the near sleeve. Leave the
                // garment's outside ink contour untouched.
                double w=Pixels.Level(Math.Min(x-l[y],r[y]-x)/3.0);
                if(sleeve[p+3]>90)w=1;
                if(y>=fingers[id]+16&&id!=1)w*=Pixels.Level((fingers[id]+23-y)/7.0);
                for(int c=0;c<3;c++)trunk.B[p+c]=Pixels.Tone(src.B[p+c]*(1-w)+shade*src.B[q+c]*w);
            }
        }
    }
    static void Lower(SideModel m,Pixels passing,Pixels[] layers,Pixels side){
        var shin=new Pixels(W,H);var shoe=new Pixels(W,H);
        // At A2 the far heel is off the ground. Trace only the continuous
        // silhouette containing the centre of the nearer ankle.
        int[] start={699,0,693,691,692,692};
        int distance=m.CalfFloor-start[m.Id];
        for(int y=m.KneeY-(m.Id==1?22:96);y<m.Floor;y++){
            int dy=m.Floor-y;
            int sy=m.CalfFloor-dy,ax=m.CalfX;
            int expand=Math.Max(0,dy-distance);
            var src=passing;
            if(m.Id==1){sy=y;ax=m.AnkleX;src=side;expand=0;}
            if(m.Id==2&&dy<157)sy-=Math.Max(0,(int)Math.Round(15*Math.Min(1,Math.Min((157-dy)/30.0,(dy-64)/42.0))));
            if(expand>0)sy=start[m.Id];
            int left=ax,right=ax;
            while(left>ax-42&&src.B[src.At(left,sy)+3]>16)left--;
            while(right<ax+110&&src.B[src.At(right,sy)+3]>16)right++;
            if(dy<30){left=ax-(m.Id==3?32:40);right=ax+110;}
            double e=Math.Min(1.0,expand/118.0);
            int shift=(int)Math.Round(e*(m.Id==0?11:m.Id==2?4:9));
            double extra=4*e+2*Math.Sin(e*Math.PI);
            for(int x=0;x<W;x++){
                int sx=ax+x-m.AnkleX-shift;
                double border=Math.Min(sx-left,right-sx)+extra;
                if(border<=0)continue;
                int row=sy;
                if(expand>0){
                    row+=Loop(expand,12);
                    sx=Math.Max(left+9,Math.Min(right-9,sx));
                }
                int q=src.At(sx,row),p=shin.At(x,y);
                int alpha=src.B[q+3];
                if(alpha<6)continue;
                if(expand>0)alpha=Pixels.Tone(255*Pixels.Level(border));
                for(int c=0;c<3;c++){
                    byte val=src.B[q+c];
                    if(expand>0)val=Pixels.Tone(val*(.68+.32*Pixels.Level(border/2.3)));
                    shin.B[p+c]=shoe.B[p+c]=val;
                }
                if(dy>=49)shin.B[p+3]=(byte)alpha;
                if(dy<=62)shoe.B[p+3]=(byte)alpha;
            }
        }
        if(m.Id==1){
            // Top and bottom contours meet on a rounded knee, not on the
            // rectangular boundary of a crop.
            shin=Mask(shin,Pixels.Stencil("M0,628 L83,601 Q86,566 111,566 Q139,566 139,601 L260,628 V887 H0Z"));
        }else{
            var thigh=new Pixels(W,H);
            for(int y=m.KneeY-96;y<m.KneeY+38;y++)for(int x=0,p=shin.At(0,y);x<W;x++,p+=4){
                if(shin.B[p+3]==0)continue;
                Buffer.BlockCopy(shin.B,p,thigh.B,p,4);
                double dx=x-(m.AnkleX+5);
                double edge=Math.Sqrt(Math.Max(0,32*32-dx*dx));
                if(y<m.KneeY)shin.B[p+3]=Pixels.Tone(shin.B[p+3]*Pixels.Level(y-m.KneeY+edge));
                else thigh.B[p+3]=Pixels.Tone(thigh.B[p+3]*Pixels.Level(m.KneeY+edge-y));
            }
            layers[SideModel.Thigh]=thigh;
        }
        layers[SideModel.Shin]=shin;layers[SideModel.Shoe]=shoe;
    }
    static void Place(Pixels atlas,Pixels part,int column,double shade){
        for(int y=0;y<H;y++)for(int x=0;x<W;x++){
            int q=part.At(x,y);
            if(part.B[q+3]==0)continue;
            int p=atlas.At(column*W+x,y);
            atlas.B[p+3]=part.B[q+3];
            for(int c=0;c<3;c++)atlas.B[p+c]=Pixels.Tone(part.B[q+c]*shade);
        }
    }
    static void CutRig(SideModel m,Pixels side,Pixels passing,int seam){
        int id=m.Id;
        var sleeve=Pixels.Stencil(Sleeve[id]);
        var arm=Mask(side,sleeve);
        var baseBody=side.Slice(0,0,W,H);
        Lining(side,baseBody,sleeve,id);
        var trunk=Mask(baseBody,Pixels.Stencil(Torso[id]));
        trunk.Fit(0,W,m.Top,m.Floor,id,seam);
        var layers=new Pixels[SideModel.Parts];
        layers[SideModel.Arm]=arm;
        layers[SideModel.Body]=trunk;layers[SideModel.Hem]=new Pixels(W,H);
        if(id!=1){
            for(int y=m.Waist-7;y<H;y++)
                for(int x=0,p=trunk.At(0,y);x<W;x++,p+=4){
                    Buffer.BlockCopy(trunk.B,p,layers[SideModel.Hem].B,p,4);
                    if(y>=m.Waist+6)trunk.B[p+3]=0;
                }
        }
        layers[SideModel.Thigh]=id==1?Mask(baseBody,Pixels.Stencil(
            "M59,407 Q97,360 148,394 L166,418 139,592 Q138,620 111,620 Q84,620 82,591 L51,440Z")):new Pixels(W,H);
        Lower(m,passing,layers,side);
        var atlas=new Pixels(W*SideModel.Parts,H);
        for(int n=0;n<=SideModel.Shoe;n++){
            Place(atlas,layers[n],n,1);
            if(n>=SideModel.Arm)Place(atlas,layers[n],n+SideModel.Far,n==SideModel.Arm?.91:.87);
        }
        atlas.Save(PathRoot+"gait"+id+".png");
    }
    static string Name(int id,string series){
        if(series=="sit")return id==0?"sit0.png":"feel"+id+"3.png";
        return (series=="aside"?"aside"+id:"stride"+id+series)+".png";
    }
    static void Outfit(SideModel m,bool onlyRig){
        Pixels passing=null;
        foreach(string series in new[]{"a","t","n","aside","sit"}){
            if(onlyRig&&series!="a"&&series!="t")continue;
            string file=Name(m.Id,series);
            Pixels input=Pixels.Load("art/"+file);
            int[] cuts=input.Divisions();
            for(int j=0;j<4;j++){
                int l=cuts[j],r=cuts[j+1],t,g;
                int[] span=input.Silhouette(l,r,out t,out g);
                if(series=="sit"){
                    input.MatchCrown(l,r,t,g,m.Id,new double[]{180,164,147,147}[j],true);
                    continue;
                }
                int seam=Pixels.Seam(span,t,g);
                input.Balance(m.Id,series,l,r,t,g);
                if(series=="a"){input.Ink(m.Id,series,l,r,t,g);continue;}
                input.MatchCrown(l,r,t,g,m.Id,180,false);
                input.Ink(m.Id,series,l,r,t,g);
                if(series=="t"&&j==0){
                    if(t!=m.Top||g!=m.Floor)throw new InvalidDataException("Unreviewed side drawing: "+file);
                    CutRig(m,input.Slice(m.SourceX,0,W,H),passing,seam);
                }
                input.Fit(l,r,t,g,m.Id,seam);
            }
            if(series=="a")passing=input;
            else if(!onlyRig)input.Save(PathRoot+file);
        }
    }
    [STAThread] static int Main(string[] args){
        Directory.CreateDirectory(PathRoot);
        if(args[0]!="rig"){
            var hood=Pixels.Load("winter.png");hood.CoatPortrait(true);hood.Save(PathRoot+"winter.png");
            var coat=Pixels.Load("art/duffle.png");coat.CoatPortrait(false);coat.Save(PathRoot+"duffle.png");
        }
        foreach(SideModel m in SideModel.All){
            if(m.Precut)continue;
            Outfit(m,args[0]=="rig");
            if(args[0]!="rig")FloorBake.Make(m.Id,PathRoot+Name(m.Id,"sit"),PathRoot+"floor"+m.Id+".png");
            Console.WriteLine("Cut and matched outfit "+m.Id);
        }
        return 0;
    }
}
