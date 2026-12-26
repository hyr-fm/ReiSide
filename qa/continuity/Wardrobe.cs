using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

// The test window has no tray or live profile. Exercise the same menu, modal
// settings dialog and INI codec, confining all disk I/O to a fictional profile.
internal static partial class Probe {
    const BindingFlags shared=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly string path=Path.Combine(Environment.CurrentDirectory,"profile-"+Guid.NewGuid().ToString("N"),"settings.ini");
    static Dictionary<string,string> cfg;
    static int[] ids;
    static object Invoke(string type,string method,params object[] args){
        return assembly.GetType(type,true).GetMethod(method,shared).Invoke(null,args);
    }
    static string Key(int id){
        return id==6?"radio-fila":id==23?"chibi-uniform":id.ToString();
    }
    static void AssertChoice(int expected){
        int visible=expected==4?5:ids.Contains(expected)?expected:0;
        Check(cfg["outfit"]==Key(expected)&&Read<int>(Read<object>(actor,"Art"),"Id")==visible,"wrong outfit "+expected);
        Check(cfg["hoodDown"]=="1"&&cfg["scale"]=="140"&&cfg["date_yesterday"]=="20260605","lost settings");
    }
    static void Reopen(int expected){
        Invoke("Shell","SaveSettings",path,cfg);
        if(pet!=null){pet.Close();frozen.Close();}
        Check(File.Exists(path),"No isolated settings file was written to "+path);
        var saved=(Dictionary<string,string>)Invoke("Shell","LoadSettings",path);
        Init(saved);
        cfg=Read<Dictionary<string,string>>(pet,"cfg");
        Check(Read<double>(actor,"Zoom")==1.4,"scale not restored on startup");
        Set(pet,"popup",new Forms.ContextMenuStrip());
        AssertChoice(expected);
    }
    static void Menu(int next,bool capture=false){
        Call(pet,"Populate");
        var popup=Read<Forms.ContextMenuStrip>(pet,"popup");
        var item=popup.Items.OfType<Forms.ToolStripMenuItem>().Single(i=>i.Text=="换装");
        Call(item,"OnDropDownShow",EventArgs.Empty);
        var menu=(Forms.ToolStripDropDownMenu)item.DropDown;
        Check(menu.ShowImageMargin&&menu.Items.Count==ids.Length,"expected just eight outfits");
        Check(menu.Items[5].Text=="蓝白外套与条纹长裙"&&menu.Items[6].Text=="米色风衣与长靴","clothing names");
        var coat=(Forms.ToolStripMenuItem)menu.Items["coat"];
        Call(coat,"OnDropDownShow",EventArgs.Empty);
        var variants=coat.DropDownItems;
        Check(variants.Count==2&&variants[0].Text=="戴上帽子"&&variants[1].Text=="放下帽子"&&
            variants[0].Image!=null&&variants[1].Image!=null&&((Forms.ToolStripMenuItem)variants[1]).Checked,
            "coat variants and remembered preference");
        for(int i=0;i<ids.Length;i++){
            var row=(Forms.ToolStripMenuItem)menu.Items[i];
            Check(row.Image!=null&&row.Checked==(cfg["outfit"]==Key(ids[i])),"menu preview "+ids[i]);
        }
        if(capture){
            menu.PerformLayout();
            using(var bitmap=new Drawing.Bitmap(menu.Width,menu.Height)){
                menu.DrawToBitmap(bitmap,menu.ClientRectangle);
                bitmap.Save("wardrobe-menu.png",Drawing.Imaging.ImageFormat.Png);
            }
        }
        if(next==4)variants[1].PerformClick();
        else menu.Items[Array.IndexOf(ids,next)].PerformClick();
        AssertChoice(next);
    }
    static void Edit(int next,bool save){
        int before;
        if(!int.TryParse(cfg["outfit"],out before))before=ids.Single(i=>Key(i)==cfg["outfit"]);
        int shown=ids.Contains(before)?before:0;
        Exception failure=null;
        pet.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
            var d=Read<Window>(pet,"dialog");
            try{
                var list=Read<ComboBox>(d,"outfit");
                var preview=Read<Image>(d,"portrait");
                Check(ids[list.SelectedIndex]==shown,"incorrect settings selection");
                var hood=Read<ComboBox>(d,"hood");
                Check(hood.SelectedIndex==1&&hood.Visibility==(shown==4?Visibility.Visible:Visibility.Collapsed),"hood state");
                if(shown==4){
                    var lowered=preview.Source;
                    hood.SelectedIndex=0;d.UpdateLayout();
                    Check(preview.Source!=lowered&&cfg["hoodDown"]=="1","hood preview changed saved preference");
                    var panel=(FrameworkElement)d.Content;
                    Check(Math.Abs(hood.TranslatePoint(new Point(),panel).Y-list.TranslatePoint(new Point(),panel).Y)<1&&
                        list.ActualWidth>=126,"hood must fit on coat row");
                    Save(Render(panel,panel.ActualWidth,panel.ActualHeight,1.5),"coat-settings.png");
                    hood.SelectedIndex=1;
                }
                var old=preview.Source;
                list.SelectedIndex=Array.IndexOf(ids,next);
                d.UpdateLayout();
                Check(preview.Source!=null&&(next==shown||preview.Source!=old)&&preview.ActualHeight>0,"missing preview");
                AssertChoice(before);
                if(next==22&&save){
                    var body=(FrameworkElement)d.Content;
                    Save(Render(body,body.ActualWidth,body.ActualHeight,1.5),"wardrobe-settings.png");
                }
                if(save)Call(d,"Save",null,null);
                else d.DialogResult=false;
            }catch(Exception e){failure=e;}
            finally{if(d.IsVisible)d.Close();}
        }));
        Call(pet,"Edit");
        if(failure!=null)throw failure;
        AssertChoice(save&&next!=shown?next:before);
    }
    static byte[] View(string pose){
        // A settings preview may have put the pet on the other half of the screen.
        Set(actor,"CanTouch",false);Set(actor,"FaceRight",false);Set(actor,"Pose",pose);
        actor.InvalidateVisual();Layout();
        return Pixels(Render(actor,pet.Width,pet.Height));
    }
    // Probe small patches of actual clothing instead of identifying an
    // outfit solely by its key. Coordinates are in the calibrated sheet.
    static void Patch(object frame,int x,int y,string part,Func<int,int,int,bool> matches){
        var origin=Read<Rect>(frame,"Source");
        var image=Read<BitmapSource>(frame,"Image");
        var b=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        var pixels=new byte[7*7*4];
        b.CopyPixels(new Int32Rect(x-(int)origin.X-3,y-(int)origin.Y-3,7,7),pixels,28,0);
        int count=0;
        for(int p=0;p<pixels.Length;p+=4)
            if(pixels[p+3]>150 && matches(pixels[p+2],pixels[p+1],pixels[p]))count++;
        Check(count>=10,"missing "+part+" at "+x+", "+y);
    }
    static void Clothes(){
        Array still=Read<Array>(Read<object>(actor,"Art"),"Still");
        object front=still.GetValue(0);
        Func<int,int,int,bool> boot=(r,g,b)=>r<120 && g<110 && b>=g && r-g<18;
        Func<int,int,int,bool> white=(r,g,b)=>r>190 && g>185 && b>180;
        Func<int,int,int,bool> brown=(r,g,b)=>r>g+25 && g>b+5;
        Patch(front,220,177,"white turtleneck",white);
        Patch(front,229,233,"pendant",(r,g,b)=>r<115 && b<130);
        Patch(front,209,320,"belt",(r,g,b)=>r<105 && g<95);
        Patch(front,234,417,"upper pleats",brown);
        Patch(front,225,492,"lower pleats",brown);
        Patch(front,152,528,"coat hem",white);
        Patch(front,185,653,"white sock cuff",white);
        Patch(front,178,722,"left boot",boot);
        Patch(front,247,722,"right boot",boot);
        Patch(front,146,857,"standing heel",boot);
        Patch(still.GetValue(1),571,745,"desk far boot",boot);
        Patch(still.GetValue(1),618,746,"desk near boot",boot);
        Patch(still.GetValue(1),639,857,"desk heel",boot);
        Patch(still.GetValue(2),1016,851,"knees heel",boot);
        Patch(still.GetValue(3),1518,742,"reading left boot",boot);
        Patch(still.GetValue(3),1578,742,"reading right boot",boot);
        int[] arches={160,624,1002};
        for(int i=0;i<arches.Length;i++){
            var pose=still.GetValue(i);
            var crop=Read<Rect>(pose,"Source");
            var image=new FormatConvertedBitmap(Read<BitmapSource>(pose,"Image"),PixelFormats.Bgra32,null,0);
            var pixel=new byte[4];
            image.CopyPixels(new Int32Rect(arches[i]-(int)crop.X,858-(int)crop.Y,1,1),pixel,4,0);
            Check(pixel[3]<40,"filled arch in pose "+i);
        }
    }
    static void ChangeInPlace(bool left){
        Prepare(2,left);
        double before=pet.Left;
        Call(pet,"Do","stand");Pulse();
        int rising=Read<int>(actor,"Transition");
        Menu(22);
        Check(rising>=0&&Read<int>(actor,"Transition")==rising,"outfit skipped rise");
        for(int i=0;i<25;i++)Pulse();
        Check(Activity()=="stand","did not stand");
        Edit(2,true);Pulse();Edit(22,true);
        for(int i=0;i<11;i++)Pulse();
        Check(Activity()=="stand"&&Math.Abs(pet.Left-before)<.01,"settings changed position or pose");
    }
    static void ShowForChange(){
        pet.Opacity=0;pet.Topmost=false;pet.Show();
        Read<DispatcherTimer>(pet,"clock").Stop();
        pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
    }
    static void DrawAfterChange(){
        pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
        Set(pet,"lastPaint",-99.0);
        Call(pet,"Tick",null,EventArgs.Empty);
        pet.UpdateLayout();
    }
    static void CheckChibiChoice(){
        ShowForChange();
        Call(pet,"Do","read");DrawAfterChange();
        int version=Read<int>(life,"BubbleVersion");
        Edit(23,false);DrawAfterChange();
        Check(Read<int>(life,"BubbleVersion")==version,"Q preview or cancel spoke");
        Edit(23,true);DrawAfterChange();
        Check(message.Text=="变小了..."&&bubble.IsVisible&&Read<string>(actor,"Pose")=="read"
            &&Read<int>(life,"BubbleVersion")==version+1,"Q caption hidden by settings notice");
        Menu(23);DrawAfterChange();
        Check(Read<int>(life,"BubbleVersion")==version+1,"Q menu selection replayed");
        Menu(22);DrawAfterChange();
        Check(message.Text==""&&Read<string>(actor,"Pose")=="read","stale Q caption");
        // Let the previous hand-to-seat transition finish before asking for a new reaction.
        for(int i=0;i<8&&Read<int>(actor,"Transition")>=0;i++){
            Set(pet,"last",Read<System.Diagnostics.Stopwatch>(pet,"elapsed").Elapsed.TotalSeconds-.11);
            DrawAfterChange();
        }
        Check(Read<int>(actor,"Transition")<0,"book not ready");
        Call(pet,"Tap",false);DrawAfterChange();
        Check(Read<string>(actor,"Pose")=="listen","missing reading overlay");
        Menu(23);DrawAfterChange();
        Check(message.Text=="变小了..."&&Read<string>(actor,"Pose")=="read"&&Read<double>(actor,"HeartUntil")==0,
              "Q menu did not resume reading");
        Reopen(23);ShowForChange();DrawAfterChange();
        Check(message.Text!="变小了...","replayed on startup");
        Console.WriteLine("Q preview, cancel, settings save, menu, interrupted tap and reopen OK.");
    }
    static void Run(){
        ids=(int[])assembly.GetType("Wardrobe").GetField("OutfitIds",shared).GetValue(null);
        Check(ids.Contains(22)&&ids.Distinct().Count()==ids.Length,"missing or duplicate outfit");
        cfg=new Dictionary<string,string>{{"outfit","4"},{"hoodDown","1"},{"scale","140"},{"date_yesterday","20260605"}};
        Reopen(4);
        Edit(22,false);
        Menu(22);
        Reopen(22);
        Clothes();
        Edit(2,false);
        Menu(2,true);
        string[] poses={"stand","desk","read","hand"};
        var original=poses.Select(View).ToArray();
        Edit(22,true);
        var dressed=poses.Select(View).ToArray();
        Reopen(22);
        for(int i=0;i<poses.Length;i++){
            Check(!dressed[i].SequenceEqual(original[i]),"identical outfits "+poses[i]);
            Check(dressed[i].SequenceEqual(View(poses[i])),"changed on restart "+poses[i]);
        }
        foreach(int id in ids.Where(id=>id!=22)){
            Menu(id);
            var before=poses.Select(View).ToArray();
            Menu(22);Menu(id);
            for(int i=0;i<poses.Length;i++)Check(before[i].SequenceEqual(View(poses[i])),"clothing leaked "+id+" "+poses[i]);
        }
        Menu(2);
        for(int i=0;i<poses.Length;i++)Check(original[i].SequenceEqual(View(poses[i])),"clothing leaked "+poses[i]);
        CheckChibiChoice();
        Edit(4,true);
        Reopen(4);
        ChangeInPlace(false);
        ChangeInPlace(true);
        // Saving unrelated settings must preserve IDs supplied by sibling builds.
        foreach(int id in new[]{21,99}.Where(id=>!ids.Contains(id))){
            cfg["outfit"]=id.ToString();
            Reopen(id);
            Edit(0,true);
        }
        Console.WriteLine("Previews, cancel, apply, INI reopen, hood preference, outfit details, four pose round trips and stationary position OK.");
    }
}
