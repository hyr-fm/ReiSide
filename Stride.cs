using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Distance in PhaseDistance is expressed at the reference standing height.
internal sealed class Stride
{
    internal const double Cycle=48.0;
    readonly Frame[] turn;
    internal readonly SideRig Side;
    public Stride(int costume) {
        if(costume<0||costume>5)throw new ArgumentOutOfRangeException("costume");
        string prefix="stride"+costume;
        Frame[] t=Sheet(prefix+"t"),n=Sheet(prefix+"n");
        turn=new[]{t[0],n[0],t[1],t[2],t[3],n[1],n[2],n[3],t[0]};
        Side=new SideRig(costume);
    }
    public Frame Turn(double phase){
        if(!(phase>0))return turn[0];
        return turn[Math.Min(turn.Length-1,(int)(Math.Min(1,phase)*turn.Length))];
    }
    public bool Profile(Frame f){return f==turn[0];}

    private static Frame[] Sheet(string name){
        var a=new Frame[4];
        Wardrobe.Sheet(name,a,new double[]{180,180,180,180});
        foreach(var frame in a)Align(frame);
        return a;
    }

    // Anchor the axis of the skull, never the changing extent of an arm, shoe or scarf.
    // Read just the upper slice of the silhouette once per frame when loading a costume.
    internal static void Align(Frame frame)
    {
        var bitmap = new FormatConvertedBitmap(frame.Image, PixelFormats.Bgra32, null, 0);
        int w = bitmap.PixelWidth, y = bitmap.PixelHeight * 4 / 100;
        int rows = Math.Max(1, bitmap.PixelHeight * 11 / 100);
        byte[] pixels = new byte[w * rows * 4];
        bitmap.CopyPixels(new System.Windows.Int32Rect(0, y, w, rows), pixels, w * 4, 0);
        int count = 0;
        double sum = 0;
        for (int row = 0, p = 3; row < rows; row++)
            for (int x = 0; x < w; x++, p += 4)
                if (pixels[p] >= 128) { sum += x + .5; count++; }
        if (count != 0) frame.Pivot = (.5 - sum / (count * (double)w)) * frame.Width;
    }
}
