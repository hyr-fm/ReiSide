using System;
#if MEDIA_SESSIONS
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media;
using Manager=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;
#endif

internal enum VideoSignal { Missing, Ended, Paused, Playing, Next }

#if MEDIA_SESSIONS
// Keep a local token for the current video. Transport controls may disappear
// briefly, or a playlist may switch items without reporting a stop.
internal sealed class VideoPlayback
{
    object session,item;
    string player;
    int decoder;
    double length;
    bool stopped;

    internal void Clear(){
        session=null;item=null;player=null;decoder=0;length=0;stopped=false;
    }
    internal void DecoderStopped(){if(session==null)stopped=true;}
    internal object Follow(object current,string family,int pid,double duration,double position){
        bool next=false;
        if(session!=null&&current!=null){
            // Rewinding the same video must respect an earlier dismissal.
            bool restarted=position>=0&&position<=5;
            bool differentLength=length>0&&duration>0&&Math.Abs(length-duration)>1;
            next=current!=session||(restarted&&differentLength);
        }else if(item!=null){
            // A cached session can survive a gap in transport controls.
            // Compare only consecutive, unambiguous decoder samples.
            bool newDecoder=decoder>0&&pid>0&&decoder!=pid;
            next=player!=family||stopped||newDecoder;
        }
        if(next)Clear();
        if(item==null)item=new object();
        if(current!=null)session=current;
        player=family;
        decoder=pid;
        if(duration>0)length=duration;
        stopped=false;
        return item;
    }
}
#endif

// One read at a time off the WPF thread. No media metadata (titles,
// thumbnails etc.), audio, screen capture or commands to a player.
internal sealed class VideoSessions
{
    internal const string Setting="enhancedVideo";
    internal const double MissingSeconds=5;
    public VideoSessions():this(true){}
    public VideoSessions(bool enhanced){Configure(enhanced);}
    public void Configure(bool enhanced){
#if MEDIA_SESSIONS
        // Retain a paused native session when the extra checks are toggled.
        if(enhanced!=(activity!=null))activity=enhanced?new VideoActivity():null;
#endif
    }
#if MEDIA_SESSIONS
    VideoActivity activity,reading;
    Task<VideoSignal> pending;
    double nextRead,started,retryAt;
    WindowsReader reader;
    object delivered;

    public VideoSignal? Poll(double now){
        if(pending!=null&&pending.IsCompleted){
            try{
                var result=pending.GetAwaiter().GetResult();
                // Discard results from before sleep or a settings change.
                if(now-started<=3&&reading==activity){
                    // Compare against what Life actually saw. A discarded
                    // result must not consume the switch to the next video.
                    if(result==VideoSignal.Playing){
                        bool changed=delivered!=null&&reader.Item!=delivered;
                        delivered=reader.Item;
                        if(changed)return VideoSignal.Next;
                    }else if(result==VideoSignal.Ended)delivered=null;
                    return result;
                }
            }catch(Exception){
                // A missing contract or denied access must leave manual watch usable.
                reader=null;retryAt=now+15;
                return VideoSignal.Missing;
            }finally{pending=null;reading=null;}
        }
        if(now<nextRead)return null;
        nextRead=now+1;
        if(pending!=null||now<retryAt)return VideoSignal.Missing;
        started=now;reading=activity;
        pending=Task.Run(()=>{
            if(reader==null)reader=new WindowsReader();
            return reader.Read(now,reading);
        });
        return null;
    }

    sealed class WindowsReader
    {
        Manager manager;
        IAsyncOperation<Manager> request;
        Session following;
        string inferredPlayer;
        readonly VideoPlayback playback=new VideoPlayback();
        internal object Item {get;private set;}
        double lastSeen;
        readonly List<KeyValuePair<Session,string>> candidates=new List<KeyValuePair<Session,string>>();

        public VideoSignal Read(double now,VideoActivity activity){
            if(manager==null){
                if(request==null)request=Manager.RequestAsync();
                if(request.Status==AsyncStatus.Started)return VideoSignal.Missing;
                try{manager=request.GetResults();}
                finally{request.Close();request=null;}
            }
            // Music may own the media keys. Only accept pause/stop from the
            // video we actually saw playing, not an unrelated paused tab.
            VideoSignal result=VideoSignal.Missing;
            if(activity==null&&inferredPlayer!=null)Forget();
            candidates.Clear();
            int playing=0;
            foreach(var session in manager.GetSessions()){
                try{
                    var info=session.GetPlaybackInfo();
                    if(info==null)continue;
                    var type=info.PlaybackType;
                    var status=info.PlaybackStatus;
                    if(status!=Status.Playing){
                        if(session==following&&(type==MediaPlaybackType.Video||inferredPlayer!=null))result=Signal(status);
                        continue;
                    }
                    // Explicit video always wins, even when an earlier music
                    // session belongs to a browser that is also decoding.
                    if(type==MediaPlaybackType.Video)return Follow(session,now,null);
                    playing++;
                    if(activity!=null&&NeedsEvidence(type)){
                        string player=VideoActivity.Player(session.SourceAppUserModelId);
                        if(player!=null)candidates.Add(new KeyValuePair<Session,string>(session,player));
                    }
                }catch(System.Runtime.InteropServices.COMException){
                    // A player can disappear while enumerating sessions.
                }
            }
            if(activity!=null){
                activity.Sample(now,playing==1&&candidates.Count==1?candidates[0].Key:null,candidates.Count!=0);
                foreach(var item in candidates)
                    if(activity.Playing(item.Key,item.Value))return Follow(item.Key,now,item.Value);
                // A paused tab must not mask a different player without
                // transport controls. Ignore the paused decoder's last frames.
                string player=activity.UnreportedPlayer(inferredPlayer);
                if(player!=null&&(result==VideoSignal.Missing||
                   result==VideoSignal.Paused&&!activity.Decoding(inferredPlayer)))
                    return Follow(null,now,player,activity.Decoder(player));
                if(following==null&&inferredPlayer!=null&&activity.StoppedDecoding(inferredPlayer))
                    playback.DecoderStopped();
            }
            // Keep the same identity across a short gap, including if the
            // first sample after a failed read is a pause rather than play.
            if(result==VideoSignal.Paused)lastSeen=now;
            else if(result==VideoSignal.Ended||now-lastSeen>=MissingSeconds)Forget();
            return result;
        }

        void Forget(){following=null;inferredPlayer=null;playback.Clear();}
        VideoSignal Follow(Session session,double now,string player,int decoder=0){
            double duration=0,position=-1;
            if(session!=null){
                try{
                    var timeline=session.GetTimelineProperties();
                    if(timeline!=null){
                        duration=timeline.EndTime.TotalSeconds-timeline.StartTime.TotalSeconds;
                        position=timeline.Position.TotalSeconds-timeline.StartTime.TotalSeconds;
                    }
                }catch(Exception){
                    // Timeline data is optional. Keep the confirmed session.
                }
            }
            following=session;lastSeen=now;inferredPlayer=player;
            Item=playback.Follow(session,player,decoder,duration,position);
            return VideoSignal.Playing;
        }
    }

    static bool NeedsEvidence(MediaPlaybackType? type){
        return !type.HasValue||type==MediaPlaybackType.Unknown||type==MediaPlaybackType.Music;
    }

    static VideoSignal Signal(Status status){
        switch(status){
            case Status.Paused:return VideoSignal.Paused;
            case Status.Stopped:case Status.Closed:return VideoSignal.Ended;
            default:return VideoSignal.Missing;
        }
    }
#else
    public VideoSignal? Poll(double now){return null;}
#endif
}
