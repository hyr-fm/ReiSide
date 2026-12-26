using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Threading;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;

// Build each menu via its actual Opening handler without opening anything
// on the user's desktop. Exercise command dispatch, including tray recovery.
internal static partial class Probe
{
    static Forms.ContextMenuStrip companion,notification;
    static void Build(Forms.ContextMenuStrip menu,bool blocked=false)
    {
        var opening=new CancelEventArgs();
        Call(menu,"OnOpening",opening);
        Check(opening.Cancel==blocked,"wrong opening state");
        if(!blocked)Check(menu.Items.Count>0,"empty menu");
    }
    static void Snapshot(Forms.ToolStrip menu,string file)
    {
        menu.CreateControl();menu.PerformLayout();
        using(var image=new Drawing.Bitmap(menu.Width,menu.Height)){
            menu.DrawToBitmap(image,menu.ClientRectangle);
            image.Save(file+".png",Drawing.Imaging.ImageFormat.Png);
        }
    }
    static Forms.ToolStripMenuItem Command(Forms.ToolStrip menu,string id)
    {
        var items=menu.Items.Find(id,true);
        Check(items.Length==1,id+" appears "+items.Length+" times");
        return (Forms.ToolStripMenuItem)items[0];
    }
    static IEnumerable<string> Texts(Forms.ToolStrip menu)
    {
        foreach(var item in menu.Items.OfType<Forms.ToolStripMenuItem>()){
            yield return item.Text;
            if(item.HasDropDownItems)foreach(string label in Texts(item.DropDown))yield return label;
        }
    }
    static void Run()
    {
        Init(new Dictionary<string,string>{{"scale","140"},{"top","0"}});
        pet.Opacity=0;pet.Show();
        Read<DispatcherTimer>(pet,"clock").Stop();
        Call(pet,"MakeTray");
        companion=Read<Forms.ContextMenuStrip>(pet,"popup");
        notification=Read<Forms.NotifyIcon>(pet,"tray").ContextMenuStrip;
        try{
            Check(companion!=notification,"shared menu");
            Build(companion);Build(notification);
            Check(companion.Items.OfType<Forms.ToolStripMenuItem>().Count()==9,"pet count");
            Check(notification.Items.OfType<Forms.ToolStripMenuItem>().Count()==7,"tray count");
            var labels=Texts(companion).Concat(Texts(notification)).ToArray();
            Check(labels.Distinct().Count()==labels.Length,"duplicate labels");
            foreach(string old in new[]{"自定义大小","偶尔散步","记忆和称呼","陪伴日记","散步","回到出发点","就在这里坐下"})
                Check(!labels.Any(t=>t.StartsWith(old)),"redundant shortcut "+old);
            int opens=Read<int>(pet,"openCount");
            var quick=Command(companion,"quick");
            Check(quick.Text=="快捷聊天"&&quick==companion.Items[0]&&Command(companion,"chat").Enabled,"chat commands");
            quick.PerformClick();
            Check(Read<int>(pet,"openCount")==opens+1,"quick chat command");
            Check(Command(companion,"eat").OwnerItem==Command(companion,"actions"),"feed outside interactions");
            Check(Command(notification,"sizes").DropDownItems.Count==8,"size presets");
            Check(Command(notification,"settings").Enabled&&Command(notification,"exit").Enabled,"settings/exit");
            Check(!Read<bool>(pet,"PassThrough")&&!Command(notification,"pass").Checked,"missing preference must start off");
            Snapshot(companion,"pet-menu");Snapshot(notification,"tray-menu");
            Snapshot(Command(companion,"actions").DropDown,"interaction-menu");
            var clothes=Command(companion,"wardrobe").DropDownItems.OfType<Forms.ToolStripMenuItem>();
            clothes.Single(row=>row.Text=="Q 版校服").PerformClick();
            Build(companion);
            Check(Read<int>(Read<object>(actor,"Art"),"Id")==23,"immediate Q outfit");
            Check(Command(companion,"wardrobe").DropDownItems.OfType<Forms.ToolStripMenuItem>()
                .Single(row=>row.Checked).Text=="Q 版校服","selection missing during switch");
            Check(Command(companion,"actions").DropDownItems.OfType<Forms.ToolStripMenuItem>().Count()==9,
                "missing chibi interactions");
            Check(Read<int>(Read<object>(actor,"Art"),"Id")==23,"change did not complete");
            Snapshot(Command(companion,"actions").DropDown,"chibi-interactions");
            Command(companion,"rest").PerformClick();Build(companion);
            Check(Command(companion,"rest").Text=="叫醒她"&&!Texts(companion).Contains("自动陪伴"),"duplicate wake");
            Command(companion,"rest").PerformClick();
            Check(!Read<bool>(life,"Resting"),"unable to wake");
            Video(life,"Playing",1);Video(life,"Paused",2);Build(notification);
            Check(Command(notification,"watch").Text.Contains("暂停"),"paused exit");
            Command(notification,"watch").PerformClick();Video(life,"Playing",3);
            Check(!Read<bool>(life,"Watching"),"dismissal lost on resume");
            Video(life,"Ended",4);
            Call(life,"Focus",15);Build(companion);
            Command(companion,"watch").PerformClick();Build(companion);Build(notification);
            Check(Command(notification,"pass").Enabled&&!Command(notification,"pass").Checked,"watch locked or enabled pass");
            Check(!Command(companion,"poses").Enabled&&!Command(companion,"actions").Enabled,"watch overrides");
            Snapshot(notification,"tray-active");
            Command(notification,"pass").PerformClick();Build(notification);
            Check(Read<bool>(life,"Watching")&&Command(notification,"pass").Checked,"watch toggle on");
            Command(notification,"ToggleHidden").PerformClick();Build(notification);
            Check(!pet.IsVisible&&Command(notification,"ToggleHidden").Text=="原地显示","manual hide");
            Check(Command(notification,"pass").Enabled&&Command(notification,"pass").Checked,"hidden watch locked pass");
            Command(notification,"pass").PerformClick();Build(notification);
            Check(Read<bool>(life,"Watching")&&!Command(notification,"pass").Checked,"hidden watch toggle off");
            var left=pet.Left;var top=pet.Top;
            Command(notification,"endFocus").PerformClick();Command(notification,"watch").PerformClick();
            Build(notification);
            Check(!Read<bool>(life,"Watching")&&!Read<bool>(life,"Focusing")&&
                !Command(notification,"pass").Checked&&!notification.Items.ContainsKey("watch")&&
                !notification.Items.ContainsKey("endFocus"),"modes not restored");
            Command(notification,"ToggleHidden").PerformClick();
            Check(pet.IsVisible&&pet.Left==left&&pet.Top==top,"show moved the figure");
            Set(pet,"dialog",frozen);Build(companion,true);Build(notification,true);Set(pet,"dialog",null);
            Call(pet,"SessionChanged",true,null);Build(companion,true);Build(notification,true);
            Call(pet,"SessionChanged",false,null);Build(companion);Build(notification);
            Console.WriteLine("9 pet / 7 tray, unique labels, chibi transition, rest, pause, hidden watch + focus, settings and lock OK");
        }finally{pet.Close();}
    }
}
