using System;
using StreamWriter=System.IO.StreamWriter;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Media;
using System.Windows.Threading;

// Isolated QA stage. The only visible window is this small practice board.
// The untouched production assembly supplies Life, Pet and the live visuals.
internal static partial class Probe {
    static Window practice;
    static TextBlock hint;
    static int outfit=2;
    static StreamWriter history;
    static string seen="";
    static void Note(string action){
        history.WriteLine("{0:HH:mm:ss.fff} {1}  {2}  {3}",DateTime.Now,action,Read<string>(life,"Pose"),Read<string>(life,"Bubble"));
        history.Flush();
    }
    static void Command(string cmd){
        if(cmd=="outfit"){
            outfit=(outfit+1)%6;
            Call(pet,"Outfit",outfit);
        }else if(cmd=="hood"){
            if(Read<int>(Read<object>(actor,"Art"),"Id")<4)Call(pet,"Outfit",4);
            Call(pet,"ToggleHood");
        }else if(cmd=="walk"){
            bool toLeft=desktopX>90;outfit=Read<int>(Read<object>(actor,"Art"),"Id");
            if(Read<string>(life,"Pose")=="walk")return;
            double at=pet.Left+pet.Width/2;
            Call(life,"Act","walk");Set(life,"actionLeft",16.0);
            Pulse(0);
            object t=Make("Trail",at,toLeft?at-300:at,toLeft?at:at+300,25,16.0,1.0,new Random(1));
            Set(pet,"trail",t);Set(actor,"Leftward",toLeft);
        }else if(cmd=="pat")Call(pet,"Touch","head");
        else Call(pet,"Do",cmd);
        Note(cmd);
    }
    static void Run(){
        Prepare(outfit,false);
        history=new StreamWriter(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"hands-on.log"),false,System.Text.Encoding.UTF8);
        practice=new Window{Title="桌宠 "+assembly.GetName().Version.ToString(3)+" · 离线动作核对",Width=670,Height=526,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=Brushes.White,
            ResizeMode=ResizeMode.NoResize,FontFamily=new FontFamily("Microsoft YaHei UI")};
        var layout=new DockPanel();
        var bar=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(8,9,8,8)};
        DockPanel.SetDock(bar,Dock.Top);layout.Children.Add(bar);
        string[] labels={"散步","坐下","读书","摸头","伸展","晚安","换一套","帽子","结束试玩"};
        string[] actions={"walk","settle","read","pat","stretch","pillow","outfit","hood","exit"};
        for(int i=0;i<actions.Length;i++){
            string a=actions[i];
            var b=new Button{Content=labels[i],Padding=new Thickness(12,6,12,6),Margin=new Thickness(3),FontSize=14};
            b.Click+=delegate{if(a=="exit")practice.Close();else Command(a);};
            bar.Children.Add(b);
        }
        hint=new TextBlock{Margin=new Thickness(18,7,12,8),Foreground=Brushes.DarkSlateGray,FontSize=13};
        DockPanel.SetDock(hint,Dock.Bottom);layout.Children.Add(hint);
        var area=new Canvas{Background=new SolidColorBrush(Color.FromRgb(239,245,248)),ClipToBounds=true};
        layout.Children.Add(area);practice.Content=layout;
        const double ratio=1.4;
        var layer=new VisualBrush(root){AutoLayoutContent=false,ViewboxUnits=BrushMappingMode.Absolute,
            Viewbox=new Rect(0,0,pet.Width,pet.Height),Stretch=Stretch.Fill};
        var sprite=new Rectangle{Fill=layer,Height=pet.Height*ratio,Width=pet.Width*ratio};
        area.Children.Add(sprite);
        sprite.MouseLeftButtonUp+=delegate(object s,System.Windows.Input.MouseButtonEventArgs e){
            var pt=e.GetPosition(sprite);var pos=new Point(pt.X/ratio,pt.Y/ratio);
            if(!Read<Rect>(actor,"Target").Contains(pos))return;
            string zone=(string)Call(pet,"Zone",pos);
            Call(pet,"Touch",zone);Note(zone);
        };
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(32)};
        var timeout=DateTime.UtcNow.AddMinutes(4);
        timer.Tick+=delegate{
            if(DateTime.UtcNow>timeout){practice.Close();return;}
            Pulse();Canvas.SetLeft(sprite,76+desktopX*ratio);Canvas.SetTop(sprite,area.ActualHeight-sprite.Height-8);
            int id=Read<int>(Read<object>(actor,"Art"),"Id");
            string state=Activity()+id+message.Text;
            if(seen!=state){
                seen=state;
                hint.Text="隔离试玩  ·  无正式档案      "+new[]{"蓝白校服","白色驾驶服","针织衫与绿裙","深色大衣与围巾","牛角扣大衣 · 戴帽","牛角扣大衣 · 放下帽子"}[id]+"      可轻点她或书本";
                Note(Activity());
            }
        };
        timer.Start();
        try{practice.ShowDialog();}finally{timer.Stop();history.Dispose();}
    }
}
