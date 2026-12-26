using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;
using Icon = System.Drawing.Icon;

// Read the EXE and the icons on our own test windows, without touching the desktop or the profile.
internal static partial class Probe
{
    [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
    static extern int SHDefExtractIcon(string file, int index, uint flags, out IntPtr large, IntPtr small, uint size);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr window, uint msg, IntPtr wParam, IntPtr lParam);

    static BitmapSource FromIcon(IntPtr icon)
    {
        Check(icon!=IntPtr.Zero, "missing HICON");
        return Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
    }
    static BitmapSource Extract(int size)
    {
        IntPtr icon;
        Check(SHDefExtractIcon(inputPath,0,0,out icon,IntPtr.Zero,(uint)size)==0, "EXE icon "+size);
        try { return FromIcon(icon); }
        finally { DestroyIcon(icon); }
    }
    static byte[] Colors(BitmapSource image)
    {
        return Pixels(new FormatConvertedBitmap(image,PixelFormats.Pbgra32,null,0));
    }
    static void Compare(BitmapSource image, BitmapSource expected, string name)
    {
        int n=expected.PixelWidth;
        Check(image.PixelWidth==n && image.PixelHeight==n, name+" size "+image.PixelWidth+" vs "+n);
        var a=Colors(image);
        var b=Colors(expected);
        long diff=0;
        for(int i=0;i<a.Length;i++)diff+=Math.Abs(a[i]-b[i]);
        double error=(double)diff/a.Length;
        Console.WriteLine("{0} {1}px | mean channel difference {2:F3}",name,n,error);
        Check(error<2,name+" differs from EXE");
    }
    static void CheckPortrait(BitmapSource image)
    {
        int n=image.PixelWidth;
        var p=Colors(image);
        int blue=0, clear=0, left=0, right=0;
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            int i=(y*n+x)*4,b=p[i],g=p[i+1],r=p[i+2],a=p[i+3];
            if((x==0||x==n-1)&&(y==0||y==n-1))Check(a<8,"opaque corner "+n);
            if(x>=n/4&&x<3*n/4&&y>=n/4&&y<3*n/4)Check(a>250,"hole in portrait "+n);
            if(a<12)clear++;
            if(a<240)continue;
            if(b>185&&g>130&&b>r+25)blue++;
            if(y>n/2&&r>130&&r>g+70&&r>b+70){if(x<n/2)left++;else right++;}
        }
        Console.WriteLine("Clear background {0}px: {1:P1}",n,(double)clear/(n*n));
        Check(blue>n*n/6&&clear>n*n/6&&left>0&&right>0,"hair, transparency or eyes "+n);
    }
    static bool HasPortrait(DependencyObject element, ImageSource portrait)
    {
        var image=element as Image;
        if(image!=null&&image.Source==portrait&&image.ActualWidth>=40)return true;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(element);i++)
            if(HasPortrait(VisualTreeHelper.GetChild(element,i),portrait))return true;
        return false;
    }
    static void CheckAbout(BitmapFrame portrait)
    {
        var pages=Read<StackPanel[]>(frozen,"pages");
        Check(pages.Length==4&&assembly.GetType("VoicePlayer")==null&&assembly.GetType("VoicePack")==null,"obsolete settings or audio");
        Call(frozen,"Page",pages.Length-1);
        var content=(FrameworkElement)frozen.Content;
        var size=new Size(440,520);
        content.Measure(size);
        content.Arrange(new Rect(size));
        content.UpdateLayout();
        Check(HasPortrait(content,portrait),"missing portrait in About");
        Save(Render(content,size.Width,size.Height,2),"about-200.png");
    }
    static void Run()
    {
        Init();
        var portrait=(BitmapFrame)frozen.Icon;
        foreach(int n in new[]{16,20,24,28,32,40,48,56,64,80,96,128,256}){
            BitmapFrame frame=null;
            foreach(var f in portrait.Decoder.Frames)if(f.PixelWidth==n)frame=f;
            Check(frame!=null,"missing ICO frame "+n);
            var shell=Extract(n);
            Save(shell,"exe-"+n+".png");
            Compare(frame,shell,"settings");
            CheckPortrait(shell);
            if(n<=64){
                using(var stream=assembly.GetManifestResourceStream("rei.ico"))
                using(var icon=new Icon(stream,n,n))
                    Compare(FromIcon(icon.Handle),shell,"notification size");
            }
        }
        Check(portrait.PixelWidth>=128,"low resolution about image");
        CheckAbout(portrait);
        Call(pet,"MakeTray");
        var tray=Read<Forms.NotifyIcon>(pet,"tray");
        var menu=tray.ContextMenuStrip;
        Check(!tray.Visible&&menu!=null&&menu==Read<Forms.ContextMenuStrip>(pet,"trayPopup")&&
            menu!=Read<Forms.ContextMenuStrip>(pet,"popup"),"independent tray menu");
        var opening=new CancelEventArgs();
        Call(menu,"OnOpening",opening);
        Check(!opening.Cancel&&menu.Items.Count>0,"empty tray menu");
        var small=Forms.SystemInformation.SmallIconSize.Width;
        Compare(FromIcon(tray.Icon.Handle),Extract(small),"tray");
        Check(frozen.ShowInTaskbar&&!pet.ShowInTaskbar,"taskbar visibility");
        var handle=new WindowInteropHelper(frozen).EnsureHandle();
        // WM_GETICON returns borrowed handles. Do not destroy them.
        Compare(FromIcon(SendMessage(handle,0x007F,IntPtr.Zero,IntPtr.Zero)),Extract(small),"title");
        Compare(FromIcon(SendMessage(handle,0x007F,new IntPtr(1),IntPtr.Zero)),Extract(Forms.SystemInformation.IconSize.Width),"taskbar");
        pet.Opacity=0;
        Set(pet,"hidden",true);
        var doubleClick=typeof(Forms.NotifyIcon).GetMethod("OnMouseDoubleClick",flags);
        foreach(var button in new[]{Forms.MouseButtons.Right,Forms.MouseButtons.Left}){
            doubleClick.Invoke(tray,new object[]{new Forms.MouseEventArgs(button,2,0,0,0)});
            Check(Read<bool>(pet,"hidden")==(button==Forms.MouseButtons.Right),"double-click recall");
        }
        frozen.Close();
        pet.Close();
    }
}
