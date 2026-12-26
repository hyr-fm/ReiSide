using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Reflection;
[assembly: AssemblyTitle(CompanionName.Display + " · 桌面陪伴")]
[assembly: AssemblyProduct(CompanionName.Display + "桌宠")]
[assembly: AssemblyVersion("2.1.11.0")]
#if PLAYTEST
[assembly: AssemblyInformationalVersion("2.1.11-test")]
#endif
internal static class Program
{
    [STAThread] public static int Main(string[] args)
    {
        bool test=args.Length>0 && args[0]=="--test";
        try{
            if(test){Verify();return 0;}
            bool fresh;
            using(var single=new Mutex(true,@"Local\"+Shell.AppName+".v1",out fresh))
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\"+Shell.AppName+".Recall.v1")){
                if(!fresh){signal.Set();return 0;}
                var app=new Application();
                app.ShutdownMode=ShutdownMode.OnMainWindowClose;
                var pet=new Pet(false);
                var wait=ThreadPool.RegisterWaitForSingleObject(signal,delegate(object o,bool t){
                    app.Dispatcher.BeginInvoke(new Action(pet.Recall));
                },null,-1,false);
                try{return app.Run(pet);}finally{wait.Unregister(null);}
            }
        }catch(Exception ex){
            if(test)File.WriteAllText("test-failed.txt",ex.ToString());
            else MessageBox.Show("桌宠未能启动或运行。"+Environment.NewLine+ex.Message,CompanionName.Display);
            return 1;
        }
    }
    static void Verify(){
        var result=new StringBuilder();
        Verification.Check(result);
        var app=new Application();app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        var life=new Life(new Dictionary<string,string>());
        life.Tick(2700,0,false);if(life.Pose!="stretch")throw new Exception("rest");
        life.Tick(2700,0,false);if(life.Pose!="offer")throw new Exception("water");
        life.Act("nap");life.Tick(900,0,false);if(!life.Napping)throw new Exception("nap");
        life.Act("wake");life.Act("eat");if(life.Affection<1)throw new Exception("bond");
        result.AppendLine("Life OK");
        string[] list={"stand","desk","knees","read","sleep","stretch","drink","eat","tilt","shy","hand","offer","smile"};
        const int catalogHeight=672;
        var catalog=new RenderTargetBitmap(Wardrobe.AppearanceIds.Length*220,catalogHeight,96,96,PixelFormats.Pbgra32);
        int column=0;
        foreach(int k in Wardrobe.AppearanceIds){
            var art=new Wardrobe(k);
            Verification.Render(art);
            Gallery.Render(art);
            var sample=new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(sample,BitmapScalingMode.HighQuality);
            using(var ctx=sample.RenderOpen()){
                var hue=(column-(column>4?1:0))%2==0?Color.FromRgb(239,244,249):Color.FromRgb(249,249,248);
                double x=column++*220;
                ctx.DrawRectangle(new SolidColorBrush(hue),null,new Rect(x,0,220,catalogHeight));
                // The two hood previews belong to one numbered coat.
                if(k!=4){
                    string number=(k<4?column:column-1).ToString("00");
                    string name=OutfitChoice.ForArt(k).ToString();
                    if(k==5)name+="（戴上帽子 / 放下帽子）";
                    var label=new FormattedText(number+"    "+name,System.Globalization.CultureInfo.CurrentCulture,
                         FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),15,Brushes.DarkSlateGray,1);
                    ctx.DrawText(label,new Point(x+(k==5?0:110)-label.Width/2,616));
                }
                for(int j=0;j<2;j++){
                    var f=art.Still[j];double scale=1.55;
                    // Reserve separate rows even for the taller seated Q uniform.
                    double w=f.Width*scale,h=f.Height*scale;
                    var cell=new Rect(x,j==0?16:332,220,j==0?289:260);
                    if(w>cell.Width||h>cell.Height)throw new Exception("wardrobe preview overflow "+k+" "+j);
                    double y=j==0?cell.Bottom-h:cell.Top+(cell.Height-h)/2;
                    ctx.DrawImage(f.Image,new Rect(x+(cell.Width-w)/2,y,w,h));
                }
            }
            catalog.Render(sample);
            var output=new RenderTargetBitmap(13*140,235,96,96,PixelFormats.Pbgra32);
            var dv=new DrawingVisual();
            using(var dc=dv.RenderOpen()){
                dc.DrawRectangle(k%2==0?Brushes.AliceBlue:Brushes.DarkSlateGray,null,new Rect(0,0,1820,235));
                for(int i=0;i<list.Length;i++){
                    var a=new Actor{Art=art,Pose=list[i],Age=.95,Time=2,Blink=i==12?1:0};
                    a.Measure(new Size(140,230));a.Arrange(new Rect(0,0,140,230));a.UpdateLayout();
                    var frame=new RenderTargetBitmap(140,230,96,96,PixelFormats.Pbgra32);
                    frame.Render(a);
                    if(a.Target.Width<24||a.Target.Width>139||a.Target.Top<0)throw new Exception(k+" "+i+" bad frame "+a.Target);
                    dc.DrawImage(frame,new Rect(140*i,0,140,230));
                    result.AppendLine(k+" "+list[i]+" "+a.Target);
                }
            }
            output.Render(dv);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(output));
            using(var file=File.Create("qa"+k+".png"))png.Save(file);
        }
        var card=new PngBitmapEncoder();card.Frames.Add(BitmapFrame.Create(catalog));
        using(var file=File.Create("衣柜预览.png"))card.Save(file);
        result.AppendLine("Stable desk and page turns OK for "+Wardrobe.AppearanceIds.Length+" looks");
        var win=new Pet(true);win.Opacity=0;win.Show();win.UpdateLayout();
        Shell.Pass(win,true);Shell.Pass(win,false);
        win.VerifyMenus();result.AppendLine("Menus OK");
        win.Hide();win.Show();win.Close();
        result.AppendLine("Window OK");File.WriteAllText("test-ok.txt",result.ToString());
        app.Shutdown();
    }
}
