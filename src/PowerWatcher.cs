using System.Runtime.InteropServices;

namespace TtDisplay;

/// <summary>Suspend / resume notifications without a window (powrprof callback).</summary>
sealed class PowerWatcher : IDisposable
{
    delegate uint Callback(IntPtr context, uint type, IntPtr setting);

    [StructLayout(LayoutKind.Sequential)]
    struct Params { public Callback Callback; public IntPtr Context; }

    [DllImport("powrprof.dll")] static extern uint PowerRegisterSuspendResumeNotification(uint flags, ref Params recipient, out IntPtr handle);
    [DllImport("powrprof.dll")] static extern uint PowerUnregisterSuspendResumeNotification(IntPtr handle);

    Params _params;
    readonly IntPtr _handle;

    public PowerWatcher(Action suspend, Action resume)
    {
        _params.Callback = (_, type, _) =>
        {
            if (type == 0x4) suspend();                  // PBT_APMSUSPEND
            else if (type is 0x7 or 0x12) resume();      // RESUMESUSPEND / RESUMEAUTOMATIC
            return 0;
        };
        PowerRegisterSuspendResumeNotification(2 /* DEVICE_NOTIFY_CALLBACK */, ref _params, out _handle);
    }

    public void Dispose() { if (_handle != IntPtr.Zero) PowerUnregisterSuspendResumeNotification(_handle); }
}
