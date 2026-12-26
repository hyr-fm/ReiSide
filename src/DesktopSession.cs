using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

// Receive changes on the pet's own dispatcher, including while hidden.
// Unknown states leave the last observation intact. Idle time is not a fallback.
internal sealed class DesktopSession : IDisposable
{
    const int WM_WTSSESSION_CHANGE=0x02B1, WTS_SESSION_LOCK=7, WTS_SESSION_UNLOCK=8;
    const int WM_POWERBROADCAST=0x0218, PBT_POWERSETTINGCHANGE=0x8013;
    const int NOTIFY_FOR_THIS_SESSION=0, DEVICE_NOTIFY_WINDOW_HANDLE=0;
    const int WTS_CURRENT_SESSION=-1, WTSSessionInfoEx=25;
    static readonly Guid SessionDisplayStatus=new Guid("2B84C20E-AD23-4DDF-93DB-05FFBD7EFCA5");

    [DllImport("wtsapi32.dll")]
    static extern bool WTSRegisterSessionNotification(IntPtr window,int flags);
    [DllImport("wtsapi32.dll")]
    static extern bool WTSUnRegisterSessionNotification(IntPtr window);
    [DllImport("wtsapi32.dll",CharSet=CharSet.Unicode)]
    static extern bool WTSQuerySessionInformation(IntPtr server,int session,int type,out IntPtr data,out int bytes);
    [DllImport("wtsapi32.dll")]
    static extern void WTSFreeMemory(IntPtr data);
    [DllImport("user32.dll")]
    static extern IntPtr RegisterPowerSettingNotification(IntPtr window,ref Guid setting,int flags);
    [DllImport("user32.dll")]
    static extern bool UnregisterPowerSettingNotification(IntPtr notification);

    readonly Action<bool?,bool?> changed;
    readonly HwndSource source;
    readonly IntPtr window;
    IntPtr power;
    bool registered,disposed;
    double retryAt;

    public DesktopSession(Window owner,Action<bool?,bool?> changed){
        this.changed=changed;
        window=new WindowInteropHelper(owner).Handle;
        source=HwndSource.FromHwnd(window);
        source.AddHook(Message);
        EnsureRegistered(0);
    }
    public void EnsureRegistered(double now){
        // Services may still be starting when Windows launches the pet.
        if(disposed||now<retryAt||registered&&power!=IntPtr.Zero)return;
        retryAt=now+10;
        if(!registered){
            registered=WTSRegisterSessionNotification(window,NOTIFY_FOR_THIS_SESSION);
            ReadInitialLock();
        }
        if(power==IntPtr.Zero){
            Guid status=SessionDisplayStatus;
            power=RegisterPowerSettingNotification(window,ref status,DEVICE_NOTIFY_WINDOW_HANDLE);
        }
    }
    void ReadInitialLock(){
        IntPtr data;int bytes;
        if(!WTSQuerySessionInformation(IntPtr.Zero,WTS_CURRENT_SESSION,WTSSessionInfoEx,out data,out bytes))return;
        try{
            // WTSINFOEXW level 1 starts at byte 8 (union alignment).
            // Read only SessionFlags, after SessionId and SessionState.
            if(bytes<20||Marshal.ReadInt32(data)!=1)return;
            int state=Marshal.ReadInt32(data,16);
            if(state==0||state==1)changed(state==0,null);
        }finally{WTSFreeMemory(data);}
    }
    IntPtr Message(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==WM_WTSSESSION_CHANGE){
            if(w==(IntPtr)WTS_SESSION_LOCK||w==(IntPtr)WTS_SESSION_UNLOCK)
                changed(w==(IntPtr)WTS_SESSION_LOCK,null);
        }else if(msg==WM_POWERBROADCAST&&w==(IntPtr)PBT_POWERSETTINGCHANGE&&l!=IntPtr.Zero){
            // POWERBROADCAST_SETTING: GUID, byte count, then MONITOR_DISPLAY_STATE.
            if((Guid)Marshal.PtrToStructure(l,typeof(Guid))==SessionDisplayStatus&&Marshal.ReadInt32(l,16)==4){
                int state=Marshal.ReadInt32(l,20);
                if(state>=0&&state<=2)changed(null,state!=0); // dimmed is still on
            }
        }
        return IntPtr.Zero;
    }
    public void Dispose(){
        if(disposed)return;
        disposed=true;
        if(!source.IsDisposed)source.RemoveHook(Message);
        if(registered)WTSUnRegisterSessionNotification(window);
        if(power!=IntPtr.Zero)UnregisterPowerSettingNotification(power);
    }
}
