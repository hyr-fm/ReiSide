using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal sealed partial class Pet
{
    Window speechHost;
    double speechInset;

    // Offscreen rendering keeps the original composite. On a real desktop
    // the caption needs its own click-through surface so it can cross the
    // pet window boundary without moving or enlarging the character.
    void DetachSpeech(Grid grid)
    {
        grid.Children.Remove(bubble);
        // Use the same device-pixel glyph advances in measurement and layout.
        // Otherwise a fractional last glyph can wrap out of a one-line HWND.
        TextOptions.SetTextFormattingMode(message,TextFormattingMode.Display);
        bubble.Margin=new Thickness(0);
        speechHost=new Window {
            Owner=this,Content=bubble,WindowStyle=WindowStyle.None,
            WindowStartupLocation=WindowStartupLocation.Manual,
            ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,
            AllowsTransparency=true,Background=Brushes.Transparent,Focusable=false,
            Opacity=0,Width=1,Height=1
        };
        speechHost.SourceInitialized+=delegate{Shell.Init(speechHost);Shell.Pass(speechHost,true);};
    }

    static Rect PanelBounds(Window panel)
    {
        if(panel==null||!panel.IsVisible)return Rect.Empty;
        return new Rect(panel.Left,panel.Top,panel.ActualWidth,panel.ActualHeight);
    }
    internal Rect QuickBounds {get{return chat!=null&&chat.IsQuick?PanelBounds(chat):Rect.Empty;}}
    internal Rect SpeechBounds {get{return PanelBounds(speechHost);}}
    internal Rect Figure {
        get { var r=Body; r.Offset(Left,Top); return r; }
    }

    void PositionSpeech()
    {
        if(speechHost==null||closed)return;
        if(!IsVisible||bubble.Visibility!=Visibility.Visible||hidden||fullscreen||life.Suspended){
            if(speechHost.IsVisible)speechHost.Hide();
            return;
        }
        Rect area=workArea.IsEmpty?Shell.Here(this):workArea;
        double dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;
        if(!speechHost.IsVisible){
            // Reattach to a live presentation source before measuring. WPF
            // suspends layout after detaching the border from the pet grid.
            speechHost.Opacity=0;
            speechHost.Left=Left;speechHost.Top=Top;
            speechHost.Show();
        }
        bubble.Measure(new Size(bubble.MaxWidth,double.PositiveInfinity));
        double w=Math.Ceiling(bubble.DesiredSize.Width*dpi)/dpi;
        double h=Math.Ceiling(bubble.DesiredSize.Height*dpi)/dpi;
        if(w<=0||h<=0)return;
        double x=Left+(Width-w)/2,y=Top+Height-speechInset-h;
        Rect body=Figure;
        if(y<area.Top)y=body.Bottom+6;
        Rect target=PanelPlacement.Fit(area,new Rect(x,y,w,h),body,QuickBounds,Rect.Empty);
        speechHost.Width=w;speechHost.Height=h;
        speechHost.Left=Math.Round(target.X*dpi)/dpi;
        speechHost.Top=Math.Round(target.Y*dpi)/dpi;
        speechHost.Topmost=Topmost;
        if(!testing)speechHost.Opacity=1;
    }
}

// A quick chat and two reminder cards can be open at the same time. Prefer
// the natural location and only change sides when something would overlap.
internal static class PanelPlacement
{
    static Rect Inside(Rect area,Rect r)
    {
        r.X=Math.Max(area.Left,Math.Min(r.X,area.Right-r.Width));
        r.Y=Math.Max(area.Top,Math.Min(r.Y,area.Bottom-r.Height));
        return r;
    }

    static bool Free(Rect r,Rect body,Rect a,Rect b)
    {
        return !r.IntersectsWith(body)&&!r.IntersectsWith(a)&&!r.IntersectsWith(b);
    }

    internal static Rect Fit(Rect area,Rect preferred,Rect body,Rect a,Rect b)
    {
        Rect initial=Inside(area,preferred);
        if(Free(initial,body,a,b))return initial;
        foreach(Rect obstacle in new[]{a,b,body}){
            if(obstacle.IsEmpty)continue;
            double w=initial.Width,h=initial.Height;
            foreach(Rect r in new[]{
                new Rect(initial.Left,obstacle.Top-h-6,w,h),
                new Rect(initial.Left,obstacle.Bottom+6,w,h),
                new Rect(obstacle.Left-w-6,initial.Top,w,h),
                new Rect(obstacle.Right+6,initial.Top,w,h)
            }){
                Rect candidate=Inside(area,r);
                if(Free(candidate,body,a,b))return candidate;
            }
        }
        return initial;
    }
}
