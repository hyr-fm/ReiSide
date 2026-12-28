using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

internal static class Verification
{
    static int count;
    static void Assert(bool ok,string what){
        count++;
        if(!ok)throw new InvalidOperationException("ReiSide check failed: "+what);
    }
    static Life NewLife(){
        var l=new Life(new Dictionary<string,string>());
        l.Clock=()=>new DateTime(2026,6,6,9,10,0);
        return l;
    }
    public static void Check(StringBuilder log){
        Assert(LocalVoice.BuiltInCount==33,"33 playable built-in voice clips");
        log.AppendLine("Built-in voice clips: "+LocalVoice.BuiltInCount);
        CheckChat(log);
        Assert(DialogueText.Format("早。今天也慢慢来。")=="早，今天也慢慢来","no full stops");
        Assert(DialogueText.Format("还在吗？嗯！……。")=="还在吗？嗯！……","keep question and ellipsis");
        Assert(DialogueText.Format("你说「早安。」。\n版本 2.1.12。")=="你说「早安。」\n版本 2.1.12","preserve quote and version");
        Assert(DialogueText.Format("示例 `a。b`，数字 3.5。")=="示例 `a。b`，数字 3.5","preserve code");
        Life l=NewLife();
        foreach(string pose in new[]{"desk","stand","knees","read","drink","stretch"}){
            l=NewLife();l.Act(pose);
            int generation=l.Generation;
            foreach(bool held in new[]{false,true}){
                l.Tap(held);
                Assert(l.Pose==pose&&l.Generation==generation&&l.Bubble.Length>0,pose+" tap must preserve activity");
            }
        }
        l=NewLife();var replies=new HashSet<string>();
        for(int n=1;n<=7;n++){
            l.Pat();replies.Add(l.Bubble);
            Assert(l.Pose=="desk"&&l.Bubble.Length>0,"words only "+n);l.Tick(.8,0,false);
        }
        Assert(replies.Count==7&&l.Bubble.Contains("我还在"),"seven replies");
        l.Tick(13,0,false);l.Pat();Assert(l.Pose=="desk"&&!l.Bubble.Contains("我还在"),"reset interval");
        l.Act("eat");l.Act("eat");l.Act("eat");Assert(l.Pose=="shy","satiated");
        l.Tick(302,300,false);Assert(l.Pose!="sleep","reading");
        l.Tick(.5,0,false);Assert(l.Pose!="wave","idle input is not an unlock");
        l.SetSession(true,null,303);l.Tick(300,0,false);
        Assert(l.Bubble=="","locked");
        l.SetSession(false,null,603);l.Tick(.5,0,false);
        Assert(l.Pose=="wave"&&l.Bubble!="","welcome after unlock");
        l.Act("nap");l.Tick(600,0,false);Assert(l.Pose=="sleep"&&l.Napping,"nap");
        l.Pat();Assert(l.Napping&&l.Pose=="sleep","keep nap");l.Act("wake");
        l.Act("walk");Assert(l.Pose=="desk","removed walk request");
        foreach(var pair in new Dictionary<string,string>{{"read","listen"},{"desk","rest"},
            {"stand","aside"},{"knees","glance"},{"drink","offer"}}){
            l=NewLife();l.Act(pair.Key);
            Assert(l.Tap(false)==pair.Value&&l.Pose==pair.Key&&l.Bubble.Length>0,"tap during "+pair.Key);
        }
        l=NewLife();l.Act("read");
        int beforeChange=l.Generation;
        l.ChangedToChibi();
        Assert(l.Pose=="read"&&l.Generation==beforeChange&&l.Bubble=="变小了...","Q caption only");
        var save=new Dictionary<string,string>();l.Save(save);
        var other=new Life(save);Assert(l.Affection==other.Affection,"migration");
        var prefs=new Dictionary<string,string>{{"talk","0"},{"pass","0"},{"Roam","False"},{"Remind","False"}};
        l=new Life(prefs);l.Act("read");l.ReactToMessage("陪我看会儿");
        Assert(l.Watching&&l.Pose=="knees"&&l.Bubble!="","watch start");
        Assert(l.Tap(false)==null&&l.Pose=="knees"&&l.Bubble!="","tap while watching");
        string first=l.Bubble;
        Assert(l.Tap(true)==null&&l.Pose=="knees"&&l.Bubble!=first,"hold while watching");
        l.Tick(7200,7200,false);l.Tick(.1,0,false);l.Save(prefs);
        Assert(l.Watching&&l.Pose=="knees"&&l.Bubble=="","watch after two hours");
        other=new Life(prefs);
        Assert(!other.Watching&&other.Talk==0&&!other.Remind&&prefs["pass"]=="0","temporary watch not saved");
        l.ReactToMessage("结束陪看");
        Assert(!l.Watching&&l.Pose=="read"&&l.Talk==0&&!l.Remind&&l.Bubble!="","restore quiet preferences");
        l=NewLife();l.Act("desk");
        l.ObserveVideo(VideoSignal.Playing,1);l.Tick(10,10,false);
        Assert(l.Watching&&l.Pose=="knees"&&l.Bubble=="","silent automatic watch");
        l.ObserveVideo(VideoSignal.Paused,11);
        Assert(l.WatchPaused&&!l.Watching&&l.Pose=="knees","pause video");
        l.ObserveVideo(VideoSignal.Playing,12);
        Assert(l.Watching&&l.Bubble=="","resume without greeting");
        l.ObserveVideo(VideoSignal.Ended,13);
        Assert(!l.Watching&&!l.WatchPaused&&l.Pose=="desk"&&l.Bubble=="","end video");
        l.ObserveVideo(VideoSignal.Playing,14);l.SetWatching(false);
        l.ObserveVideo(VideoSignal.Paused,15);l.ObserveVideo(VideoSignal.Playing,16);
        Assert(!l.WatchSession&&l.Pose=="desk","same video stayed dismissed");
        l.ObserveVideo(VideoSignal.Next,17);
        Assert(l.Watching&&l.Pose=="knees"&&l.Bubble=="","next video without stop");
        l=NewLife();l.Talk=0;l.SetSession(true,null,0);l.Tick(350,302,false);
        l.SetSession(false,null,350);l.Tick(.3,0,false);
        Assert(l.Bubble==""&&l.Pose=="wave","silent welcome");
        l=NewLife();l.Tick(3700,0,true);Assert(l.Pose=="desk","pause");
        l.Tick(2700,2700,false);Assert(l.Pose=="stretch"&&l.RestReminder.Expanded&&!l.WaterReminder.Pending,"rest while reading");
        l.RestReminder.Complete();
        l.Tick(2700,5400,false);Assert(l.Pose=="offer"&&l.RestReminder.Expanded&&l.WaterReminder.Expanded,"both due while reading");
        l.WaterReminder.Snooze();
        l.Tick(WorkReminder.CardSeconds,0,false);
        Assert(l.RestReminder.Pending&&!l.RestReminder.Expanded&&!l.WaterReminder.Pending,"rest marker");
        l.RestReminder.Expand();l.RestReminder.Complete();
        l.Tick(WorkReminder.SnoozeMinutes*60-WorkReminder.CardSeconds,0,false);
        Assert(!l.RestReminder.Pending&&l.WaterReminder.Expanded&&l.Pose=="offer","water returns once");
        l.Remind=false;l.Tick(7200,0,false);Assert(!l.ShowReminders&&!l.WaterReminder.Pending,"reminders off");
        l=NewLife();l.ObserveVideo(VideoSignal.Playing,0);l.Tick(7200,7200,false);
        Assert(l.ShowReminders&&l.WaterReminder.Pending&&l.RestReminder.Pending&&!l.WaterReminder.Expanded&&!l.RestReminder.Expanded&&l.Pose=="knees"&&l.Bubble=="","quiet watch markers");
        l.ObserveVideo(VideoSignal.Paused,7200);l.Tick(0,0,false);
        Assert(l.WaterReminder.Expanded&&l.RestReminder.Expanded,"both watch cards");
        l.WaterReminder.Complete();l.RestReminder.Collapse();
        l.ObserveVideo(VideoSignal.Playing,7201);l.Tick(1,0,false);
        l.ObserveVideo(VideoSignal.Paused,7202);l.Tick(1,0,false);
        Assert(!l.WaterReminder.Pending&&l.RestReminder.Pending&&!l.RestReminder.Expanded,"watch replay duplicated reminders");
        l=NewLife();l.Days=7;
        for(int j=0;j<60;j++)l.Tick(1,0,false);
        Assert(l.Bubble==""&&l.Pose=="desk","anniversary during typing");
        l.Tick(40,40,false);Assert(l.Pose=="flowers","anniversary after a pause");
        foreach(int h in new[]{12,18,23}){
            l=NewLife();l.Clock=()=>new DateTime(2026,6,1,h,10,0);l.Tick(33,33,false);
            Assert(l.Pose==(h==12?"eat":h==18?"wave":"pillow"),"schedule");
        }
        l=NewLife();bool reading=false;
        for(int j=0;j<1800;j++){
            l.Tick(1,0,false);reading|=l.Pose=="read";
            Assert(l.Bubble==""&&(l.Pose=="desk"||l.Pose=="read"),"busy posture");
        }
        Assert(reading,"busy reading");
        l=NewLife();l.Tick(17,7,false);Assert(l.Pose=="desk","no automatic eye contact at the desk");
        l=NewLife();l.Talking=true;
        l.Tick(1900,2,false);Assert(l.Pose=="desk","no walk or unsolicited messages during chat");
        foreach(var pair in new Dictionary<string,string>{
            {"我回来啦","wave"},{"一起喝水吧","offer"},{"可以牵手吗","hand"},{"送我一朵花","flowers"},
            {"请给我画一只猫","drawing"},{"给你一个饭团","eat"},{"牵牵手","hand"},{"陪我工作","read"},{"晚安","pillow"},
            {"挥手","wave"},{"挥挥手","wave"},{"微笑","smile"},{"比个心","heart"},{"伸懒腰","stretch"},
            {"绫波丽，整理一下头发吧","hair"},{"理理头发","hair"},{"抱着枕头","pillow"},{"转头看看","aside"}
        }){
            l.Emotion("calm");l.ReactToMessage(pair.Key);l.Reply("……嗯。");
            Assert(l.Pose==pair.Value,"chat gesture "+pair.Key);
        }
        l=NewLife();l.Emotion("calm");l.ReactToMessage("不要牵手");Assert(l.Pose=="desk","negative");
        foreach(string mood in new[]{"happy","shy","concern","tired","relax","curious","calm"}){
            l.Emotion(mood);l.Reply("……嗯。");Assert(l.Pose=="desk"&&l.Generation==0,"mood "+mood);
        }
        l=NewLife();l.Talking=true;l.ReactToMessage("换个地方走走");Assert(l.Pose=="desk","walk command retired");
        l.ReactToMessage("先别走");Assert(l.Pose=="desk","stop here");
        l.ReactToMessage("一起专注25分钟");Assert(l.Focusing&&l.FocusLeft==1500&&l.Pose=="read","focus");
        l.Tick(1499,0,false);Assert(l.Pose=="read","quiet");l.Tick(2,0,false);
        Assert(!l.Focusing&&l.Pose=="offer","end focus");
        l.ReactToMessage("一起专注半小时");Assert(l.FocusLeft==1800,"half hour");l.Tick(1800,0,true);
        Assert(l.Pose=="read","fullscreen quiet");l.Tick(.1,0,false);Assert(l.Pose=="offer","delayed end focus");
        l.ReactToMessage("一起专注四十五分钟");Assert(l.FocusLeft==2700,"chinese duration");
        l.ReactToMessage("取消专注");Assert(!l.Focusing,"cancel focus");
        l.ReactToMessage("一起专注１５分钟");Assert(l.FocusLeft==900,"wide duration");
        l=NewLife();l.ReactToMessage("换个地方走走");Assert(l.Pose!="walk","respect fixed position");
        l.Act("read");
        foreach(string passive in new[]{"我今天去散步了","我想换个地方工作","我刚刚戴上帽子了","他说晚安",
                "我回来的路上下雨了","为什么要喝水？","我刚才喝水了","我刚才和朋友牵手了","不要牵手",
                "不要动","我不想坐下来","换个地方走走","不要挥手","他说要比心","“整理头发”",
                "刚才伸懒腰了","为什么要微笑","我在抱枕头","不要转头","她让我摸摸头"}){
            bool command=false;l.DeskRequest=delegate(string action){command=true;};
            int generation=l.Generation;
            l.ReactToMessage(passive);
            Assert(!command&&l.Pose=="read"&&l.Generation==generation,"ordinary conversation preserves pose "+passive);
        }
        l.Focus(15);l.ReactToMessage("不要结束专注");l.ReactToMessage("我不想结束专注");
        Assert(l.Focusing&&l.Pose=="read","negated focus command");
        l=NewLife();l.Act("stand");
        for(int j=0;j<60;j++)l.Tick(1,0,false);
        l.Tap(false);l.Tick(.3,0,false);
        Assert(l.Pose=="stand"&&l.Bubble.Length>0,"busy work must not override manual standing");
        l.Act("nap");l.Act("pat");
        Assert(l.Pose=="sleep"&&l.Napping&&l.Bubble=="……嗯，我还在","menu touch while napping");
        l=new Life(new Dictionary<string,string>{{"Roam","True"},{"walkMin","1"},{"walkMax","1"},{"talk","0"},{"Remind","False"}});
        l.Clock=()=>new DateTime(2026,6,6,9,10,0);
        for(int n=0;n<1440;n++){l.Tick(60,180,false);Assert(l.Pose!="walk","legacy preferences must stay in place");}
        log.AppendLine("Life, tap reactions, fixed position OK: "+count+" checks");
    }
    static void CheckChat(StringBuilder log){
        string dir=Path.Combine(Environment.CurrentDirectory,"mock-"+Guid.NewGuid().ToString("N"));
        var mock=new ChatStore(dir);
        Assert(mock.FirstRun&&!mock.Online&&!mock.HasKey,"clean offline launch");
        mock.SetProfile("小青","喜欢雨声");
        Life quiet=NewLife();quiet.Record=mock.Record;
        quiet.Tap(false);quiet.Tap(true);
        Assert(mock.Diary.Count==1&&mock.Diary[0].Text.Contains("碰了我")&&!mock.Diary[0].Text.Contains("摸了"),"different touches in diary");
        quiet.Pat();Assert(mock.Diary[0].Text.Contains("摸了摸我的头"),"pat in diary");
        Func<string,string> send=s=>mock.ReplyAsync(s).GetAwaiter().GetResult();
        Assert(send("我是谁？").Contains("小青"),"nickname");
        send("记住，我喜欢热可可");
        Assert(send("你记得我喜欢什么吗？").Contains("热可可"),"likes");
        send("我昨天很累了");
        Assert(mock.YesterdayMood=="累","recorded mood");
        var morning=NewLife();
        DateTime now=new DateTime(2028,1,1,20,0,0);
        morning.Clock=()=>now;
        var overnight=new ChatStore(Path.Combine(dir,"overnight"),morning.Clock);
        overnight.ConnectCare(morning);
        overnight.ReplyAsync("今天有点累").GetAwaiter().GetResult();
        now=now.Date.AddDays(1).AddHours(9);
        morning.Tick(33,5,false);
        Assert(morning.Pose=="listen"&&morning.Bubble.Contains("累"),"yesterday");
        foreach(string q in new[]{"陪我工作","早安","你好","摸摸头","想牵手","给你一个饭团","我想静静","你能画只猫吗","想和你喝水","晚安"}){
            var line=send(q);
            Assert(line.Length>0&&!line.Contains("模型")&&!line.Contains("离线")&&!line.Contains("AI"),"natural chat "+q);
        }
        var reloaded=new ChatStore(dir);
        Assert(reloaded.History.Count==28&&reloaded.Diary.Count==1&&reloaded.Memories.Count>=2,"persistence");
        reloaded.ClearHistory();reloaded.DeleteDiary(DateTime.Today);reloaded.Record("read");
        var recovered=new ChatStore(dir);
        Assert(recovered.Diary.Count==0&&recovered.History.Count==0&&recovered.Memories.Count>=2,"local deletion");
        recovered.Reset();
        Assert(new ChatStore(dir).FirstRun&&recovered.Memories.Count==0,"new relationship");
        log.AppendLine("Offline chat, preferences, history, diary, reset OK");
    }
    public static void Capture(FrameworkElement element,string path){
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth),(int)Math.Ceiling(element.ActualHeight),96,96,PixelFormats.Pbgra32);
        bmp.Render(element);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create(path))encoder.Save(file);
    }
    public static void Render(Wardrobe art){
        Assert(DeskLids.Amount(0,0)==0&&DeskLids.Amount(12,0)==0&&DeskLids.Amount(20,0)==1&&
            DeskLids.Amount(21.55,0)==0&&DeskLids.Amount(0,1)==1,"soft eyes");
        VerifyDesk(art);
        VerifyBook(art);
        double prior=181;
        foreach(Frame bend in art.Floor){
            Assert(bend.Height<prior&&prior-bend.Height<=21&&Math.Abs(bend.Pivot)+bend.Width*.5<80,"floor transition");
            prior=bend.Height;
        }
        Assert(prior-art.Still[2].Height<=21,"grounded seat");
        string[] animations={"look","tilt","smile","shy","hair","wave","offer","hand","drawing","flowers","listen","yawn",
             "look","tilt","smile","shy","hair","wave","offer","hand","drawing","flowers","listen","yawn",
             "aside","aside","aside","aside","desk","desk","desk","desk","hair","pillow","read","sleep",
             "stand","read","hand","aside","drink","eat","pillow","pillow","pillow","knees","stretch","desk"};
        var output=new RenderTargetBitmap(1440,880,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();var distinct=new HashSet<string>();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(art.Id%2==0?Brushes.AliceBlue:Brushes.DarkSlateGray,null,new Rect(0,0,1440,880));
            for(int i=0;i<animations.Length;i++){
                double age=i==33?2:i==42?4.5:i==43?7:i==44?13:i==34?5.6:.85;
                var a=new Actor{Art=art,Pose=animations[i],Age=age,Time=i*.21};
                if(i>=12&&i<24)a.FaceRight=true;
                if(i>=24&&i<28)a.Age=(i-24)*.22;
                if(i>=28&&i<32)a.Transition=i-28;
                if(i==38)a.HeartUntil=a.Time+1.55;
                a.Measure(new Size(120,218));a.Arrange(new Rect(0,0,120,218));a.UpdateLayout();
                var bmp=new RenderTargetBitmap(120,218,96,96,PixelFormats.Pbgra32);bmp.Render(a);
                if(i>=12&&i<24){
                    var rendered=new byte[120*218*4];bmp.CopyPixels(rendered,120*4,0);
                    using(var hash=System.Security.Cryptography.SHA256.Create())
                        distinct.Add(Convert.ToBase64String(hash.ComputeHash(rendered)));
                }
                var r=a.Target;Assert(r.Left>=0&&r.Right<=120&&r.Top>=0&&r.Height>=80,"render "+art.Id+" "+i+" "+r);
                dc.DrawImage(bmp,new Rect(120*(i%12),220*(i/12),120,218));
            }
        }
        Assert(distinct.Count==12,"distinct reactions");
        output.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(output));
        using(var file=File.Create("sheet"+art.Id+".png"))png.Save(file);
    }
    // Use two different clocks (blink and idle age). Testing the same frame
    // twice would miss the old full-painting changes at 8 s and during a blink.
    static void VerifyDesk(Wardrobe art){
        const int w=370;
        int h=art.Id==Wardrobe.Chibi?440:344;
        var bounds=art.Id==Wardrobe.Chibi?ChibiEyes.DeskBounds:DeskLids.Bounds(art.Id);
        var a=new Actor{Art=art,Pose="desk",Zoom=2.5};
        var old=new byte[w*h*4];var now=new byte[old.Length];
        Rect fixedPose=Rect.Empty;
        int activeFrames=0;
        foreach(double t in new double[]{0,2.41,2.45,2.50,2.55,2.61,2.68,2.75,7.99,8,8.01,
                18.48,18.6,18.9,19.2,20.5,21,21.38,21.5,21.6,35.99,36,36.1}){
            a.Age=a.Time=t;a.Blink=DeskLids.Blink(t-2.4);
            a.LookX=Math.Cos(t);a.LookY=Math.Sin(t);
            a.InvalidateVisual();a.Measure(new Size(w,h));a.Arrange(new Rect(0,0,w,h));a.UpdateLayout();
            var pic=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);pic.Render(a);
            pic.CopyPixels(now,w*4,0);
            if(t==0){
                Buffer.BlockCopy(now,0,old,0,now.Length);
                fixedPose=a.Target;
                Rect crop=art.Still[1].Source;
                double scale=fixedPose.Height/crop.Height;
                bounds=new Rect(fixedPose.X+(bounds.X-crop.X)*scale,fixedPose.Y+(bounds.Y-crop.Y)*scale,
                    bounds.Width*scale,bounds.Height*scale);
                bounds.Inflate(1,1);continue;
            }
            Assert(a.Target==fixedPose,"desk alignment "+art.Id+" "+t);
            bool changed=false;
            for(int j=0;j<now.Length;j++){
                if(now[j]==old[j])continue;
                int p=j/4;
                if(!bounds.Contains(p%w,p/w))throw new Exception("desk moved outside eyes "+art.Id+" "+t);
                changed=true;
            }
            if(changed)activeFrames++;
            if(a.LidAmount==0)Assert(!changed,"reopened eyes did not return to rest");
        }
        Assert(activeFrames>=8,"desk blink animation "+art.Id);
    }
    // Compare the pixels of the actual program. During a page turn the face,
    // clothes, hands, feet and chair must remain exactly fixed.
    static void VerifyBook(Wardrobe art){
        int width=art.Id==Wardrobe.Chibi?500:380,height=art.Id==Wardrobe.Chibi?880:758;
        var f=art.Still[3];
        var source=BookPage.Bounds(art.Id);
        var board=new DrawingVisual();
        var original=new byte[width*height*4];
        var pixels=new byte[original.Length];
        int frames=0;
        using(var dc=board.RenderOpen()){
            for(int i=0;i<=8;i++){
                var a=new Actor{Art=art,Pose="read",Zoom=5,PageStart=-i*BookPage.Seconds/8};
                a.Measure(new Size(width,height));a.Arrange(new Rect(0,0,width,height));a.UpdateLayout();
                var png=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);png.Render(a);
                var bounds=new Rect(a.Target.Left+(source.X-f.Source.X)*a.Target.Width/f.Source.Width,
                    a.Target.Top+(source.Y-f.Source.Y)*a.Target.Height/f.Source.Height,
                    source.Width*a.Target.Width/f.Source.Width,source.Height*a.Target.Height/f.Source.Height);
                bounds.Inflate(2,2);png.CopyPixels(pixels,width*4,0);
                if(i==0)Buffer.BlockCopy(pixels,0,original,0,pixels.Length);
                int changed=0;
                for(int j=0;j<pixels.Length;j++){
                    if(original[j]==pixels[j])continue;
                    int p=j/4;
                    if(!bounds.Contains(p%width,p/width))throw new Exception("book drift "+art.Id+" "+i);
                    changed++;
                }
                if(changed>0)frames++;
                if(i==8)Assert(changed==0,"page settles");
                var box=new Rect(i*158,0,157,158);
                dc.DrawRectangle(Brushes.AliceBlue,null,box);
                dc.PushClip(new RectangleGeometry(box));
                dc.DrawImage(png,new Rect(box.X+79-bounds.X-bounds.Width/2,60-bounds.Bottom,width,height));
                dc.Pop();
            }
        }
        Assert(frames>=6,"visible page "+art.Id);
        var img=new RenderTargetBitmap(1422,158,96,96,PixelFormats.Pbgra32);img.Render(board);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));
        using(var file=File.Create("book"+art.Id+".png"))enc.Save(file);
    }
}
