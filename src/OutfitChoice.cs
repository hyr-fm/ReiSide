using System;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing=System.Drawing;
using Imaging=System.Drawing.Imaging;

// A wardrobe choice is stable across releases. A drawing index is not:
// the duffle coat alone has two drawings and a separate hood preference.
internal sealed class OutfitChoice
{
    internal static readonly OutfitChoice[] All={
        new OutfitChoice("0",0), new OutfitChoice("1",1), new OutfitChoice("2",2),
        new OutfitChoice("3",3), new OutfitChoice("4",4),
        new OutfitChoice("radio-fila",Wardrobe.RadioFila), new OutfitChoice("22",Wardrobe.McEva),
        new OutfitChoice("chibi-uniform",Wardrobe.Chibi)
    };
    internal readonly string Key;
    internal readonly int Id;
    OutfitChoice(string key,int id){Key=key;Id=id;}
    public override string ToString(){return Id==4?"牛角扣连帽大衣":Wardrobe.NameOf(Id);}
    internal static OutfitChoice Read(Dictionary<string,string> settings){
        string key;
        if(settings!=null&&settings.TryGetValue("outfit",out key))
            foreach(var choice in All)if(choice.Key==key)return choice;
        return All[0];
    }
    internal static OutfitChoice ForArt(int id){
        if(id==5)id=4;
        foreach(var choice in All)if(choice.Id==id)return choice;
        throw new ArgumentOutOfRangeException("id");
    }
    internal static int WithHood(int id,bool down){return id==4&&down?5:id;}

    // Cache only the small portraits, never the pose sheets they came from.
    static readonly Dictionary<int,BitmapSource> portraits=new Dictionary<int,BitmapSource>();
    internal static BitmapSource Portrait(int id){
        if(!portraits.ContainsKey(id)){
            var source=Wardrobe.Preview(id);
            double ratio=Math.Min(1,320.0/source.PixelHeight);
            var scaled=new TransformedBitmap(source,new ScaleTransform(ratio,ratio));
            var copy=new WriteableBitmap(new FormatConvertedBitmap(scaled,PixelFormats.Pbgra32,null,0));
            copy.Freeze();portraits[id]=copy;
        }
        return portraits[id];
    }
    internal static Drawing.Bitmap MenuIcon(int id,int height){
        var source=Portrait(id);
        double ratio=(double)height/source.PixelHeight;
        var image=new TransformedBitmap(source,new ScaleTransform(ratio,ratio));
        var format=Imaging.PixelFormat.Format32bppPArgb;
        var icon=new Drawing.Bitmap(image.PixelWidth,image.PixelHeight,format);
        var data=icon.LockBits(new Drawing.Rectangle(0,0,icon.Width,icon.Height),Imaging.ImageLockMode.WriteOnly,format);
        try{image.CopyPixels(System.Windows.Int32Rect.Empty,data.Scan0,data.Stride*icon.Height,data.Stride);}
        finally{icon.UnlockBits(data);}
        return icon;
    }
}
