#if MEDIA_SESSIONS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

// A media session's app id and the name of its decoder process need not
// match (e.g. Quark.Player vs quark.exe). Keep only the player family.
internal sealed class VideoActivity
{
    internal static string Player(string id){
        if(string.IsNullOrEmpty(id))return null;
        string name=id.Substring(Math.Max(id.LastIndexOf('\\'),id.LastIndexOf('/'))+1).ToLowerInvariant();
        if(name.EndsWith(".exe",StringComparison.Ordinal))name=name.Substring(0,name.Length-4);
        // Chromium may append a profile, or use a dot-prefixed data directory.
        if(name.StartsWith("msedge.",StringComparison.Ordinal)||name.StartsWith(".edge",StringComparison.Ordinal)||
           name.StartsWith("microsoft.microsoftedge_",StringComparison.Ordinal))return "msedge";
        if(name.StartsWith("chrome.",StringComparison.Ordinal)||name.StartsWith(".chrome",StringComparison.Ordinal))return "chrome";
        switch(name){
            case "msedge":case "chrome":case "firefox":case "brave":case "vivaldi":case "opera":
            case "360chrome":case "360se":case "qqbrowser":case "sogouexplorer":
            case "vlc":case "mpv":case "mpvnet":case "wmplayer":case "mpc-hc":case "mpc-hc64":
            case "mpc-be":case "mpc-be64":case "bilibili":case "youku":case "qiyi":case "qqlive":
                return name;
            case "potplayer":case "potplayermini":case "potplayermini64":return "potplayer";
            case "quark":case "quark.player":case "quarkplayer":return "quark";
            case "baidunetdisk":case "baidunetdiskunite":case "baidunetdiskhost":
            case "baidunetdiskplayerlaunch":case "baidunetdiskrender":return "baidunetdisk";
            case "thunder":case "thunderstart":case "xmp":case "xmpplayer":case "aplayer":
            case "xlplayer":case "xunleiplayer":return "thunder";
            case "alipan":case "aliyundrive":case "阿里云盘":return "alipan";
            default:return null;
        }
    }

    // This flag is system-wide. A request by itself could be a presentation.
    const int SystemExecutionState=16;
    const uint DisplayRequired=2;
    [DllImport("powrprof.dll")]
    static extern uint CallNtPowerInformation(int level,IntPtr input,int bytes,out uint state,int size);
    [DllImport("kernel32.dll")]
    static extern bool ProcessIdToSessionId(uint pid,out uint sessionId);
    static bool DisplayRequested(){
        uint state;
        return CallNtPowerInformation(SystemExecutionState,IntPtr.Zero,0,out state,4)==0&&(state&DisplayRequired)!=0;
    }

    Dictionary<string,long> totals=new Dictionary<string,long>();
    readonly Dictionary<string,int> decoders=new Dictionary<string,int>();
    readonly HashSet<string> decoding=new HashSet<string>();
    readonly HashSet<string> sustained=new HashSet<string>();
    int desktop=-1;
    double retryAt,lastSample=double.NegativeInfinity;
    double displayStart=double.NegativeInfinity,playStart;
    bool display,displayHeld;
    object candidate;

    internal static int DecoderPid(string key){
        // GPU Engine instances are pid_N_..._engtype_VideoDecode. On some
        // adapters decoding and encoding share a "Video Codec Engine".
        if(!key.StartsWith("pid_",StringComparison.OrdinalIgnoreCase)||
           key.IndexOf("_engtype_video",StringComparison.OrdinalIgnoreCase)<0)return 0;
        string engine=key.Substring(key.LastIndexOf('_')+1).Replace(" ","");
        if(!engine.Equals("videodecode",StringComparison.OrdinalIgnoreCase)&&
           !engine.Equals("videocodec",StringComparison.OrdinalIgnoreCase)&&
           !engine.Equals("videocodecengine",StringComparison.OrdinalIgnoreCase))return 0;
        int pid,end=key.IndexOf('_',4);
        return end>4&&int.TryParse(key.Substring(4,end-4),out pid)&&pid>0?pid:0;
    }

    // Read just the GPU video counters. Enumerating .NET performance
    // categories can block the first media poll for several seconds.
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)]
    static extern uint PdhOpenQuery(string source,IntPtr data,out IntPtr query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)]
    static extern uint PdhAddEnglishCounter(IntPtr query,string path,IntPtr data,out IntPtr counter);
    [DllImport("pdh.dll")]
    static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)]
    static extern uint PdhGetRawCounterArray(IntPtr counter,ref uint size,out uint count,IntPtr buffer);
    [DllImport("pdh.dll")]
    static extern uint PdhCloseQuery(IntPtr query);
    [StructLayout(LayoutKind.Sequential)]
    struct RawCounter {
        public uint Status;
        public System.Runtime.InteropServices.ComTypes.FILETIME Time;
        public long FirstValue,SecondValue;
        public uint MultiCount;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct CounterItem {
        public IntPtr Name;
        public RawCounter Value;
    }
    static readonly int itemSize=Marshal.SizeOf(typeof(CounterItem));
    static Dictionary<string,long> RunningTimes(){
        const uint moreData=0x800007D2;
        const string path=@"\GPU Engine(*_engtype_Video*)\Running Time";
        IntPtr query,counter;
        if(PdhOpenQuery(null,IntPtr.Zero,out query)!=0)return null;
        try{
            if(PdhAddEnglishCounter(query,path,IntPtr.Zero,out counter)!=0||PdhCollectQueryData(query)!=0)return null;
            uint bytes=0,count;
            if(PdhGetRawCounterArray(counter,ref bytes,out count,IntPtr.Zero)!=moreData||bytes==0||bytes>int.MaxValue)return null;
            IntPtr buffer=Marshal.AllocHGlobal((int)bytes);
            try{
                if(PdhGetRawCounterArray(counter,ref bytes,out count,buffer)!=0||count>bytes/itemSize)return null;
                var values=new Dictionary<string,long>();
                for(int i=0;i<count;i++){
                    var item=(CounterItem)Marshal.PtrToStructure(IntPtr.Add(buffer,i*itemSize),typeof(CounterItem));
                    // PDH_CSTATUS_VALID_DATA and PDH_CSTATUS_NEW_DATA.
                    if(item.Value.Status>1||item.Name==IntPtr.Zero)continue;
                    string key=Marshal.PtrToStringUni(item.Name);
                    values[key]=item.Value.FirstValue;
                }
                return values;
            }finally{Marshal.FreeHGlobal(buffer);}
        }finally{PdhCloseQuery(query);}
    }

    void ReadDecoders(double now){
        if(now<retryAt)return;
        try{
            if(desktop<0)using(var self=Process.GetCurrentProcess())desktop=self.SessionId;
            var next=RunningTimes();
            if(next==null){totals.Clear();retryAt=now+30;return;}
            foreach(var item in next){
                long before;
                if(!totals.TryGetValue(item.Key,out before)||item.Value<=before)continue;
                int pid=DecoderPid(item.Key);
                if(pid==0)continue;
                uint session;
                if(!ProcessIdToSessionId((uint)pid,out session)||session!=desktop)continue;
                string player=Player(Shell.ProcessName((uint)pid));
                if(player==null)continue;
                int previous;
                // Several GPU processes can belong to the same browser.
                // Only a unique decoder can identify an unreported player.
                decoders[player]=decoders.TryGetValue(player,out previous)&&previous!=pid?0:pid;
            }
            totals=next;
        }catch(Exception){
            // Disabled counters, transient driver resets and access restrictions
            // must never break Windows video sessions or manual watch.
            totals.Clear();decoders.Clear();retryAt=now+30;
        }
    }

    internal void Sample(double now,object singlePlayer,bool anyPlayer){
        bool required=DisplayRequested();
        decoders.Clear();
        if(now-lastSample>3)totals.Clear();
        if(required||anyPlayer)ReadDecoders(now);
        else totals.Clear();
        Observe(now,singlePlayer,required,decoders.Keys);
    }

    // Keep the policy separate from the Windows queries so it can be
    // replayed with synthetic samples without looking at a user's desktop.
    internal void Observe(double now,object singlePlayer,bool required,IEnumerable<string> players){
        bool continuous=now-lastSample<=3;
        // A browser may decode a preview frame while its audio tab starts.
        // Require activity from the same player on consecutive samples.
        sustained.Clear();
        if(continuous){
            sustained.UnionWith(decoding);
            sustained.IntersectWith(players);
        }
        displayHeld=continuous&&required&&display;
        decoding.Clear();
        decoding.UnionWith(players);
        // A display request already present at startup or after sleep has
        // no observed start. Don't attribute it to an unrelated audio tab.
        if(!continuous)displayStart=double.NegativeInfinity;
        else if(required&&!display)displayStart=now;
        if(!continuous||candidate!=singlePlayer){candidate=singlePlayer;playStart=now;}
        lastSample=now;
        display=required;
    }

    internal bool Playing(object session,string player){
        // For software decoding, pair a new display request with the start
        // of the sole playing session. Ignore an already-held display lock.
        return sustained.Contains(player)||displayHeld&&(decoding.Count==0||Decoding(player))&&candidate!=null&&candidate==session
            &&Math.Abs(displayStart-playStart)<=1.5;
    }

    internal bool Decoding(string player){return decoding.Contains(player);}
    internal bool WithoutSession {get{return displayHeld&&sustained.Count!=0;}}
    internal string UnreportedPlayer(string preferred){
        if(!WithoutSession)return null;
        if(sustained.Contains(preferred))return preferred;
        foreach(string player in sustained)return player;
        return null;
    }
    internal int Decoder(string player){
        int pid;
        return player!=null&&decoders.TryGetValue(player,out pid)?pid:0;
    }
    internal bool StoppedDecoding(string player){return !display&&!Decoding(player);}
}
#endif
