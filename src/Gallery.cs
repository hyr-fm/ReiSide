using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Globalization;

// A small set of reproducible visual tests. Nothing here runs during normal use.
internal static class Gallery
{
    static Brush ColorOf(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    static void Caption(DrawingContext dc,string text,double size,double x,double y,string hex,bool bold=false,bool centered=false){
        var face=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal);
        var line=new FormattedText(text,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,face,size,ColorOf(hex),1.0);
        dc.DrawText(line,new Point(centered?x-line.Width/2:x,y));
    }
    static RenderTargetBitmap Draw(Wardrobe art,string pose,double age,double zoom,int w,int h){
        var actor=new Actor{Art=art,Pose=pose,Time=0,Age=age,Zoom=zoom,HeartUntil=pose=="hand"?1.55:0};
        actor.Measure(new Size(w,h));actor.Arrange(new Rect(0,0,w,h));actor.UpdateLayout();
        var img=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        img.Render(actor);
        if(actor.Target.Top<0||actor.Target.Left<0||actor.Target.Right>w)
            throw new Exception("cropped pose "+pose+" "+art.Id+" "+actor.Target);
        return img;
    }
    static void Export(DrawingVisual picture,string name,int w,int h){
        var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        image.Render(picture);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using(var file=File.Create(name+".png"))png.Save(file);
    }
    static readonly double[] Tilt={.05,.19,.36,.85}, Aside={.07,.2,.45,.9};
    static void FaceCheck(Wardrobe art) {
        var v=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
        var frames=new Frame[]{art.Still[0],art.Still[1],art.Still[1],art.Still[1],art.Still[1],art.Still[2],art.Still[3],art.Aside(.45),
            art.React(0),art.Tilt(.9),art.React(2),art.React(3),art.React(4),art.Aside(.9),art.React(5),art.React(7),
            art.React(6),art.React(8),art.React(9),art.React(10),art.React(11),art.Action[2],art.Action[3],art.Tilt(.25)};
        using(var dc=v.RenderOpen()){
            for(int i=0;i<frames.Length;i++){
                Frame f=frames[i];double z=4.6;
                var box=new Rect(195*(i%8),188*(i/8),194,187);
                dc.DrawRectangle(ColorOf(i%2==0?"#F1F5F9":"#263448"),null,box);
                dc.PushClip(new RectangleGeometry(box));
                double x=box.Left+97-f.Width*z/2+((i>=1&&i<=4)?f.Width*z*.1:i==5?-23:0);
                var dest=new Rect(x,box.Top+10,f.Width*z,f.Height*z);
                dc.DrawImage(f.Image,dest);
                if(i>=1&&i<=4){
                    double amount=new double[]{0,0,.48,1,.22}[i];
                    if(art.Id==Wardrobe.Chibi)ChibiEyes.Draw(dc,1,f,dest,amount,0,0);
                    else DeskLids.Draw(dc,art.Id,f.Source,dest,amount);
                }
                dc.Pop();
            }
        }
        Export(v,"faces"+art.Id,1560,564);
    }
    public static void Render(Wardrobe art){
        FaceCheck(art);
        var v=new DrawingVisual();
        using(var dc=v.RenderOpen()){
            dc.DrawRectangle(ColorOf("#F2F6FC"),null,new Rect(0,0,1440,340));
            dc.DrawRectangle(ColorOf("#233448"),null,new Rect(0,340,1440,302));
            for(int i=0;i<4;i++){
                var a=Draw(art,"tilt",Tilt[i],1.65,178,335);
                var b=Draw(art,"aside",Aside[i],1.65,178,335);
                dc.DrawImage(a,new Rect(180*i,0,178,335));
                dc.DrawImage(b,new Rect(720+180*i,0,178,335));
            }
            var poses=new[]{"hand","tilt","smile","shy","wave","offer","drawing","listen","flowers"};
            for(int i=0;i<poses.Length;i++){
                var a=Draw(art,poses[i],.95,1.35,160,293);
                dc.DrawImage(a,new Rect(160*i,340,160,293));
            }
        }
        Export(v,"angles"+art.Id,1440,642);
        if(art.Id!=0)return;
        var gallery=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(gallery,BitmapScalingMode.HighQuality);
        using(var dc=gallery.RenderOpen()){
            dc.DrawRectangle(ColorOf("#F7F9FC"),null,new Rect(0,0,1160,844));
            Caption(dc,CompanionName.Display,28,40,24,"#1E354F",true);
            dc.DrawLine(new Pen(ColorOf("#C8D5E2"),1),new Point(142.5,33),new Point(142.5,55));
            Caption(dc,"陪伴手记   /   互动篇",16,163,33,"#5A748C");
            Caption(dc,"开启「鼠标穿透」时，按住",15,833,34,"#506A82");
            dc.DrawRoundedRectangle(Brushes.White,new Pen(ColorOf("#C7D3E0"),1),
                new Rect(1018.5,30.5,38,26),6,6);
            Caption(dc,"Alt",15,1037,33,"#304F6D",true,true);
            Caption(dc,"再互动",15,1066,34,"#506A82");

            var light=new LinearGradientBrush(Color.FromRgb(222,236,249),Color.FromRgb(246,233,232),0);
            light.GradientStops.Add(new GradientStop(Color.FromRgb(233,237,248),.48));
            dc.DrawRoundedRectangle(light,null,new Rect(32,86,1096,382),22,22);
            Caption(dc,"轻点她，陪她一会儿",22,62,106,"#1E3955",true);
            Caption(dc,"轻点哪里都可以，双击只打开快捷聊天，连点从第三下起换台词",16,280,112,"#536D87");
            var small=new Wardrobe(Wardrobe.Chibi);
            var replies=new[]{"叫我吗？","一起看吗？","一起看到最后吧"};
            var counts=new[]{"站立时  ·  回头看你","读书时  ·  抬眼回应","陪看时  ·  继续抱膝"};
            var samples=new[]{Draw(art,"aside",.95,1.06,202,205),Draw(art,"listen",.95,1.32,202,205),Draw(small,"knees",.95,1.29,202,205)};
            for(int i=0;i<3;i++){
                int x=224+356*i;
                ReplyBubble(dc,x,153,i==2?180:126,replies[i]);
                dc.DrawEllipse(ColorOf("#1247607D"),null,new Point(x,413),63,4);
                dc.DrawImage(samples[i],new Rect(x-101,213,202,205));
                Caption(dc,counts[i],16,x,427,"#435E7B",true,true);
            }

            var dusk=new LinearGradientBrush(Color.FromRgb(39,66,93),Color.FromRgb(28,43,65),20);
            dc.DrawRoundedRectangle(dusk,null,new Rect(32,486,1096,326),22,22);
            Caption(dc,"想让她做点什么？",22,62,505,"#F4F8FF",true);
            Caption(dc,"快速双击她打开快捷聊天，试着对她说下面的短句。",16,280,511,"#D1E1EF");
            var poses=new[]{"hand","drawing","wave","read"};
            var requests=new[]{"牵牵手","给我画只猫","挥挥手","陪我工作"};
            for(int i=0;i<4;i++){
                int x=184+i*264;
                double zoom=i==0||i==2?1.08:1.31;
                var actor=Draw(art,poses[i],.95,zoom,210,208);
                dc.DrawEllipse(ColorOf("#350B1524"),null,new Point(x,746),54,4);
                dc.DrawImage(actor,new Rect(x-105,541,210,208));
                Caption(dc,"「"+requests[i]+"」",18,x,761,"#F0F6FF",false,true);
            }
        }
        Export(gallery,"互动预览",1160,844);
    }
    static void ReplyBubble(DrawingContext dc,double x,double y,double width,string words){
        var rect=new Rect(x-width/2,y,width,48);
        var shadow=rect;shadow.Offset(0,3);
        dc.DrawRoundedRectangle(ColorOf("#0E294360"),null,shadow,19,19);
        dc.DrawRoundedRectangle(Brushes.White,null,rect,19,19);
        var tail=new StreamGeometry();
        using(var g=tail.Open()){
            g.BeginFigure(new Point(x-21,y+46),true,true);
            g.QuadraticBezierTo(new Point(x-19,y+53),new Point(x-23,y+59),false,false);
            g.QuadraticBezierTo(new Point(x-11,y+56),new Point(x-7,y+46),false,false);
        }
        dc.DrawGeometry(Brushes.White,null,tail);
        Caption(dc,words,19,x+4,y+10,"#293F5B",false,true);
    }
}

