using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;

// Only explicit events select clips. Chat text, captions and model replies never
// become paths. Valid external takes override the corresponding built-in slots.
internal sealed class LocalVoice
{
    internal const string Setting="localVoice",Startup="voiceOnLaunch",OnExit="voiceOnExit",Pace="voicePace";
    internal const string Morning="早安",Night="晚安",Welcome="欢迎回来",
        Name="呼唤",Food="喂食",Gift="收礼",Pat="摸头",Hand="牵手",Tap="轻点",Care="关心",
        Timer="计时结束",Farewell="告别";
    internal const string HandSpell="握手，是让彼此亲近的咒语";
    internal const string FarewellCaption="再见";
    // A slot has one meaning. Extra takes beyond the table repeat the base
    // meaning. Only alternatives with the same meaning can replace a bad file.
    static readonly Dictionary<string,string[]> meanings=new Dictionary<string,string[]>{
        {Morning,new[]{"早安"}},{Night,new[]{"晚安"}},{Welcome,new[]{"欢迎回来"}},
        {Name,new[]{"嗯","怎么了","怎么了",CompanionName.Display}},
        {Food,new[]{"谢谢","给我的","好吃"}},
        {Gift,new[]{"谢谢","礼物","这就是开心吗","谢谢","给我的"}},
        {Pat,new[]{"嗯","很开心"}},{Hand,new[]{"握手",HandSpell,"很暖"}},
        {Tap,new[]{"怎么了","找我有事吗","嗯","你在做什么","有什么我能做的吗"}},
        {Care,new[]{"有什么我能做的吗","你在做什么","我在这里的时候会帮你","我也会守护的"}},
        {Timer,new[]{"时间到了"}},{Farewell,new[]{FarewellCaption}}
    };
    static readonly char[] punctuation="，,。！？!?～~…\r\n".ToCharArray();
    // Only read the opening of a reply to an already recognized event. A
    // later word, quoted command or arbitrary model text cannot start a cue.
    internal static string Meaning(string cue,string caption){
        string line=(caption??"").Trim().TrimStart('…');
        if(cue==Hand&&line==HandSpell)return line;
        if((cue==Night||cue==Morning)&&line.StartsWith("嗯，",StringComparison.Ordinal))line=line.Substring(2);
        int end=line.IndexOfAny(punctuation);
        string lead=end<0?line:line.Substring(0,end).TrimEnd();
        switch(lead){
            case "早":case "早上好":case "おはよう":case "おはようございます":return "早安";
            case "おやすみ":case "おやすみなさい":return "晚安";
            case "さよなら":case "さようなら":case "またね":case "下次见":case "下次再见":return FarewellCaption;
            case "おかえり":case "おかえりなさい":case "你回来了":case "回来了啊":return "欢迎回来";
            case "什么":case "什么事":return "怎么了";
            case "有事吗":case "有什么事吗":return "找我有事吗";
            case "谢谢你":return "谢谢";
            case "给我的吗":case "是给我的吗":return "给我的";
            case "很好吃":return "好吃";
            case "有点开心":case "我很开心":return "很开心";
            case "你的手很暖":case "暖暖的":return "很暖";
            case "我是"+CompanionName.Display:return CompanionName.Display;
            default:return lead;
        }
    }
    readonly string folder;
    readonly Func<string,bool> play;
    readonly Action stop;
    Func<bool> deviceBusy;
    readonly Func<int,int> draw;
    Dictionary<string,string> variants=new Dictionary<string,string>();
    double lastInteraction=double.NegativeInfinity,playingUntil;
    string playing;

    // The dispatcher receives actual completion without blocking the window.
    // Explicit mute and session lock can still close the current player.
    sealed class Output {
        MediaPlayer current;
        readonly VoiceOutput pcm=new VoiceOutput();
        internal bool Busy(){return current!=null||pcm.Busy();}
        internal bool Start(string path){
            if(Busy())return false;
            try {
                byte[] data;
                if(waves.TryGetValue(path,out data))return pcm.Start(data);
                var player=new MediaPlayer();
                current=player;
                player.MediaEnded+=Finished;
                player.MediaFailed+=Finished;
                player.Volume=1;
                player.Open(new Uri(path,UriKind.Absolute));
                player.Play();
                return true;
            }catch(IOException){}
            catch(InvalidOperationException){}
            catch(ArgumentException){}
            catch(NotSupportedException){}
            catch(UnauthorizedAccessException){}
            catch(COMException){}
            Stop();
            return false;
        }
        void Finished(object sender,EventArgs args){
            if(sender==current)Stop();
        }
        internal void Stop(){
            var player=current;
            current=null;
            pcm.Stop();
            if(player==null)return;
            player.MediaEnded-=Finished;
            player.MediaFailed-=Finished;
            try {player.Close();}
            catch(InvalidOperationException){}
            catch(COMException){}
        }
    }

    public LocalVoice(string directory,Func<string,bool> start,Action cancel,Func<int,int> random,bool includeBuiltIns){
        useBuiltIns=includeBuiltIns;
        folder=Path.Combine(directory,"语音");
        play=start;stop=cancel;draw=random;
    }
    internal static LocalVoice BesideExecutable(){
        var output=new Output();
        return new LocalVoice(AppDomain.CurrentDomain.BaseDirectory,output.Start,output.Stop,new Random().Next,true){
            deviceBusy=output.Busy
        };
    }
    // Greetings can be a day (and a restart) apart. Remember only a slot
    // number. Never pass a file name supplied by settings to the player.
    internal void RememberVariants(Dictionary<string,string> settings){variants=settings;}
    internal static int ReadPace(Dictionary<string,string> settings){
        int value;
        return int.TryParse(Life.Value(settings,Pace),out value)&&value>=0&&value<=2?value:1;
    }
    static bool TimedInteraction(string cue){
        return cue!=Morning&&cue!=Welcome&&cue!=Night&&cue!=Timer&&cue!=Farewell;
    }
    internal bool IsPlaying(double now){
        // Simulated output uses the fixture's original PCM length.
        return deviceBusy!=null?deviceBusy():now<playingUntil;
    }
    bool Ready(string cue,double now){
        if(cue==null||!meanings.ContainsKey(cue)||IsPlaying(now))return false;
        if(!TimedInteraction(cue))return true;
        int pace=ReadPace(variants);
        return now-lastInteraction>=(pace==0?30:pace==1?5:0);
    }
    static bool Matches(string[] allowed,int slot,string meaning){
        return allowed[slot<=allowed.Length?slot-1:0]==meaning;
    }
    // Only prefer a stock line if that particular take is usable. No
    // directory scan or random draw while paused, playing or cooling down.
    internal bool Available(string cue,double now,string caption){
        if(!Ready(cue,now))return false;
        string meaning=Meaning(cue,caption);
        for(int i=1;i<=5;i++)
            if(Matches(meanings[cue],i,meaning)&&Resolve(cue,i)!=null)return true;
        return false;
    }
    // A resource name can only come from the cue table, never from settings.
    const string Prefix="voice.";
    static readonly Dictionary<string,byte[]> waves=VoiceData.Open();
    static readonly Dictionary<string,double> embedded=ReadBuiltIns();
    readonly bool useBuiltIns;
    internal static int BuiltInCount {get{return embedded.Count;}}
    static string FileName(string cue,int slot){
        return cue+(slot==1?"":"-"+slot)+".wav";
    }
    static Dictionary<string,double> ReadBuiltIns(){
        var found=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(string cue in meanings.Keys){
            for(int i=1;i<=5;i++){
                string key=Prefix+FileName(cue,i);
                byte[] wave;
                if(!waves.TryGetValue(key,out wave))continue;
                using(var data=new MemoryStream(wave,false)){
                    double duration=Seconds(data);
                    if(duration>0)found.Add(key,duration);
                }
            }
        }
        return found;
    }
    sealed class Clip {
        internal string source;
        internal int slot;
        internal double duration;
    }
    Clip Resolve(string cue,int slot){
        string name=FileName(cue,slot),path=Path.Combine(folder,name);
        double duration=ExternalSeconds(path);
        if(duration>0)return new Clip{source=path,slot=slot,duration=duration};
        if(useBuiltIns&&embedded.TryGetValue(Prefix+name,out duration))
            return new Clip{source=Prefix+name,slot=slot,duration=duration};
        return null;
    }
    internal static int ExternalCount(){
        string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"语音");
        if(!Directory.Exists(folder))return 0;
        int total=0;
        foreach(string cue in meanings.Keys)
            for(int i=1;i<=5;i++)if(ExternalSeconds(Path.Combine(folder,FileName(cue,i)))>0)total++;
        return total;
    }
    internal void Stop(){
        if(playing==null)return;
        playing=null;playingUntil=0;
        try {stop();}
        catch(DllNotFoundException){}
        catch(EntryPointNotFoundException){}
    }

    // Validate short uncompressed PCM before playback. Allow metadata chunks
    // (e.g. LIST from ffmpeg) and never substitute a system beep.
    static double ExternalSeconds(string path){
        if(!File.Exists(path))return 0;
        try {
            using(var data=File.OpenRead(path))return Seconds(data);
        }catch(IOException){return 0;}
        catch(UnauthorizedAccessException){return 0;}
        catch(System.Security.SecurityException){return 0;}
    }
    static double Seconds(Stream data){
        try {
            using(var r=new BinaryReader(data)){
                var s=r.BaseStream;
                if(s.Length<44||s.Length>2*1024*1024||
                   r.ReadUInt32()!=0x46464952||r.ReadUInt32()!=s.Length-8||
                   r.ReadUInt32()!=0x45564157)return 0;
                int rate=0,block=0,bytes=0;
                while(s.Position+8<=s.Length){
                    uint id=r.ReadUInt32(),size=r.ReadUInt32();
                    long end=s.Position+size+(size&1);
                    if(end>s.Length)return 0;
                    if(id==0x20746d66){ // fmt
                        if(rate!=0||size<16||r.ReadUInt16()!=1)return 0;
                        block=2*r.ReadUInt16();
                        int hz=r.ReadInt32();
                        if((block!=2&&block!=4)||hz<8000||hz>48000)return 0;
                        rate=hz*block;
                        if(r.ReadInt32()!=rate||r.ReadUInt16()!=block||r.ReadUInt16()!=16)return 0;
                    }else if(id==0x61746164){ // data
                        if(rate==0||bytes!=0||size==0||size%block!=0)return 0;
                        bytes=(int)size;
                    }
                    s.Position=end;
                }
                return s.Position==s.Length&&bytes>0&&bytes<=8*rate?(double)bytes/rate:0;
            }
        }catch(IOException){return 0;}
        catch(UnauthorizedAccessException){return 0;}
        catch(System.Security.SecurityException){return 0;}
    }

    internal bool TryPlay(string cue,double now,string caption){
        if(!Ready(cue,now))return false;
        string meaning=Meaning(cue,caption);
        string[] allowed=meanings[cue];
        if(Array.IndexOf(allowed,meaning)<0)return false;
        string key="voiceSlot_"+cue,saved;
        variants.TryGetValue(key,out saved);
        Clip last=null;
        var choices=new List<Clip>();
        for(int i=1;i<=5;i++){
            if(!Matches(allowed,i,meaning))continue;
            Clip candidate=Resolve(cue,i);
            if(candidate==null)continue;
            if(i.ToString()==saved)last=candidate;
            else choices.Add(candidate);
        }
        // Rotate equivalent takes. Prefer the complete first goodnight.
        Clip chosen=last;
        if(choices.Count>0){
            int first=cue==Night&&saved==null?choices.FindIndex(c=>c.slot==2):-1;
            chosen=choices[first>=0?first:draw(choices.Count)];
        }
        if(chosen==null)return false;
        try {if(!play(chosen.source))return false;}
        catch(DllNotFoundException){return false;}
        catch(EntryPointNotFoundException){return false;}
        variants[key]=chosen.slot.ToString();
        playing=cue;playingUntil=now+chosen.duration;
        if(TimedInteraction(cue))lastInteraction=now;
        return true;
    }
}

internal sealed partial class Life
{
    internal Func<string,string,bool> Voice;
    internal Func<string,string,bool> VoiceAvailable;
    bool greetedThisRun;
    int launchBubble=-1;
    string launchCue;
    internal bool VoicePaused {
        get {return Suspended||WatchSession||Focusing||focusDue||Talk==0;}
    }
    bool CanSpeak(string cue){
        if(Voice==null||VoicePaused||Resting&&cue!=LocalVoice.Night)return false;
        if((cue==LocalVoice.Care||cue==LocalVoice.Timer)&&(Apps.Quiet||schedule.Night.Includes(Clock())))return false;
        return true;
    }
    // Only choose from the current gesture's own replies. Never rewrite a
    // model reply, a scheduled reminder, a personal message or a tap burst.
    string VoicedLine(string cue,params string[] lines){
        if(VoiceAvailable==null||!CanSpeak(cue))return null;
        string previous=LocalVoice.Meaning(cue,lastLine),fallback=null;
        // Shuffle before checking files. A line following a long run of
        // silent captions must not be more likely to play than other takes.
        var order=(string[])lines.Clone();
        for(int n=0;n<order.Length;n++){
            int pick=rng.Next(n,order.Length);
            string line=order[pick];order[pick]=order[n];
            if(line==lastLine||!VoiceAvailable(cue,line))continue;
            if(LocalVoice.Meaning(cue,line)!=previous)return line;
            fallback=line;
        }
        return fallback;
    }
    internal bool Speak(string cue,string caption){
        if(!CanSpeak(cue)||string.IsNullOrEmpty(caption))return false;
        if(!string.IsNullOrEmpty(Nick)){
            if(caption.StartsWith(Nick+"，",StringComparison.Ordinal))caption=caption.Substring(Nick.Length+1);
            else if((cue==LocalVoice.Night||cue==LocalVoice.Morning)&&caption.StartsWith("嗯，"+Nick+"，",StringComparison.Ordinal))
                caption=caption.Substring(Nick.Length+3);
        }
        return Voice(cue,caption);
    }
    // A new process greets once. The date only decides the first long unlock
    // of a morning, independently of how many times the app was restarted.
    internal void ArrivalVoice(bool unlock){
        DateTime now=Clock();
        if((unlock?Apps.Quiet:Apps.BlocksGreeting)||schedule.Night.Includes(now))return;
        string day=now.ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture);
        if(!unlock){
            if(greetedThisRun||launchCue==null||BubbleVersion!=launchBubble||!Speak(launchCue,Bubble))return;
            greetedThisRun=true;
            if(launchCue==LocalVoice.Morning)dates["morning"]=day;
            return;
        }
        if(now.Hour>=6&&now.Hour<12&&dates["morning"]!=day&&Speak(LocalVoice.Morning,"早安")){
            dates["morning"]=day;
            Say(Address("早安，欢迎回来"));
        }else Speak(LocalVoice.Welcome,Bubble);
    }
}

internal sealed partial class Pet
{
    LocalVoice voice;
    int startupVoice=-1;
    bool VoiceBlocked {
        get {return closed||leaving||hidden||fullscreen||life.VoicePaused||!Flag(LocalVoice.Setting);}
    }
    void BeginGreeting(bool firstMeeting){
        if(closed||leaving||hidden||fullscreen)return;
        if(life.GreetOnLaunch(firstMeeting)&&!VoiceBlocked&&Flag(LocalVoice.Startup))
            startupVoice=life.BubbleVersion;
    }
    void ConnectVoice(LocalVoice pack){
        voice=pack;
        voice.RememberVariants(cfg);
        life.VoiceAvailable=(cue,line)=>!VoiceBlocked&&voice.Available(cue,elapsed.Elapsed.TotalSeconds,line);
        life.Voice=delegate(string cue,string caption){
            if(VoiceBlocked||!voice.TryPlay(cue,elapsed.Elapsed.TotalSeconds,caption))return false;
            Dirty();
            return true;
        };
    }
    void StopVoice(){
        startupVoice=-1;
        if(voice!=null)voice.Stop();
    }
    // Give the first media-session poll a chance to suppress a startup
    // greeting. Don't replay it if another interaction has already taken over.
    void UpdateVoice(double now,bool videoChecked){
        if(voice==null||leaving)return;
        if(VoiceBlocked){StopVoice();return;}
        if(startupVoice<0||!videoChecked&&now<1.1)return;
        bool current=life.BubbleVersion==startupVoice;
        startupVoice=-1;
        if(Flag(LocalVoice.Startup)&&current&&!pressed&&!rightPressed&&!menuOpen&&
           double.IsInfinity(chatClicks.Due)&&dialog==null&&!life.Talking)
            life.ArrivalVoice(false);
    }
}
