using System.Runtime.InteropServices;

namespace TtDisplay;

/// <summary>
/// Hidden window that receives logoff / shutdown. Console control events are not delivered for those
/// to processes that load user32/gdi32, so a top-level window is needed.
/// </summary>
sealed class SessionWatcher
{
    delegate nint WndProc(nint hwnd, uint msg, nint wp, nint lp);

    [StructLayout(LayoutKind.Sequential)]
    struct WndClass { public uint Style; public nint Proc; public int ClsExtra, WndExtra; public nint Instance, Icon, Cursor, Background, Menu, ClassName; }

    [StructLayout(LayoutKind.Sequential)]
    struct Msg { public nint Hwnd; public uint Message; public nint WParam, LParam; public uint Time; public int X, Y; }

    [DllImport("user32.dll")] static extern ushort RegisterClassW(ref WndClass wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32.dll")] static extern nint DefWindowProcW(nint hwnd, uint msg, nint wp, nint lp);
    [DllImport("user32.dll")] static extern int GetMessageW(out Msg msg, nint hwnd, uint min, uint max);
    [DllImport("user32.dll")] static extern nint DispatchMessageW(ref Msg msg);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint GetModuleHandleW(string? name);

    readonly WndProc _proc;                              // kept alive as long as the window exists

    public SessionWatcher(Action ending)
    {
        _proc = (hwnd, msg, wp, lp) =>
        {
            if (msg == 0x11) { ending(); return 1; }     // WM_QUERYENDSESSION
            if (msg == 0x16 && wp != 0) ending();        // WM_ENDSESSION
            return DefWindowProcW(hwnd, msg, wp, lp);
        };
        new Thread(() =>
        {
            const string cls = "ttdisplay_session";
            var wc = new WndClass { Proc = Marshal.GetFunctionPointerForDelegate(_proc), Instance = GetModuleHandleW(null), ClassName = Marshal.StringToHGlobalUni(cls) };
            RegisterClassW(ref wc);
            CreateWindowExW(0, cls, "ttdisplay", 0, 0, 0, 0, 0, 0, 0, wc.Instance, 0);
            while (GetMessageW(out var m, 0, 0, 0) > 0) DispatchMessageW(ref m);
        }) { IsBackground = true }.Start();
    }
}
