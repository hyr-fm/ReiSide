using System;
#if MEDIA_SESSIONS
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media;
using Manager=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;
#endif

internal enum VideoSignal { Missing, Ended, Paused, Playing }

// One read at a time, off the WPF thread. No callbacks to a closed window,
// media controls, app identifiers, titles, thumbnails, audio or volume queries.
internal sealed class VideoSessions
{
    internal const double MissingSeconds=5;
#if MEDIA_SESSIONS
    Task<VideoSignal> pending;
    double nextRead,started,retryAt;
    WindowsReader reader;

    public VideoSignal? Poll(double now){
        if(pending!=null&&pending.IsCompleted){
            try{
                var result=pending.GetAwaiter().GetResult();
                // Discard a sample taken before sleep or a long UI stall.
                if(now-started<=3)return result;
            }catch(Exception){
                // A missing contract or denied access must leave manual watch usable.
                reader=null;retryAt=now+15;
                return VideoSignal.Missing;
            }finally{pending=null;}
        }
        if(now<nextRead)return null;
        nextRead=now+1;
        if(pending!=null||now<retryAt)return VideoSignal.Missing;
        started=now;
        pending=Task.Run(()=>{
            if(reader==null)reader=new WindowsReader();
            return reader.Read(now);
        });
        return null;
    }

    sealed class WindowsReader
    {
        Manager manager;
        IAsyncOperation<Manager> request;
        Session following;
        double lastSeen;

        public VideoSignal Read(double now){
            if(manager==null){
                if(request==null)request=Manager.RequestAsync();
                if(request.Status==AsyncStatus.Started)return VideoSignal.Missing;
                try{manager=request.GetResults();}
                finally{request.Close();request=null;}
            }
            // Music may own the media keys. Only accept pause/stop from the
            // video we actually saw playing, not an unrelated paused tab.
            VideoSignal result=VideoSignal.Missing;
            foreach(var session in manager.GetSessions()){
                try{
                    var info=session.GetPlaybackInfo();
                    if(info==null)continue;
                    VideoSignal signal=Classify(info.PlaybackType,info.PlaybackStatus);
                    if(signal==VideoSignal.Playing){following=session;lastSeen=now;return signal;}
                    if(session==following)result=signal;
                }catch(System.Runtime.InteropServices.COMException){
                    // A player can disappear while enumerating sessions.
                }
            }
            // Keep the same identity across a short gap, including if the
            // first sample after a failed read is a pause rather than play.
            if(result==VideoSignal.Paused)lastSeen=now;
            else if(result==VideoSignal.Ended||now-lastSeen>=MissingSeconds)following=null;
            return result;
        }
    }

    internal static VideoSignal Classify(MediaPlaybackType? type,Status status){
        if(type!=MediaPlaybackType.Video)return VideoSignal.Missing;
        switch(status){
            case Status.Playing:return VideoSignal.Playing;
            case Status.Paused:return VideoSignal.Paused;
            case Status.Stopped:case Status.Closed:return VideoSignal.Ended;
            default:return VideoSignal.Missing;
        }
    }
#else
    public VideoSignal? Poll(double now){return null;}
#endif
}
