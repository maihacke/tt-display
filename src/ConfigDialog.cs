using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace TtDisplay;

/// <summary>
/// --config: a small Win32 window with a round preview, a list of the designs and the autostart check box.
/// Runs only on demand, so it costs nothing while closed.
/// </summary>
static class ConfigDialog
{
    const string Task = "ttdisplay";
    const int IdOk = 1, IdCancel = 2, IdDesigns = 100, IdAutostart = 200, IdStartStop = 300, IdStatus = 301, IdGif = 303, IdColors = 304, IdUpdate = 305;
    const uint Child = 0x40000000 | 0x10000000, TabStop = 0x10000, Group = 0x20000;   // WS_CHILD | WS_VISIBLE

    delegate nint WndProc(nint hwnd, uint msg, nint wp, nint lp);
    [StructLayout(LayoutKind.Sequential)]
    struct WndClass { public uint Style; public nint Proc; public int ClsExtra, WndExtra; public nint Instance, Icon, Cursor, Background, Menu, ClassName; }
    [StructLayout(LayoutKind.Sequential)]
    struct Msg { public nint Hwnd; public uint Message; public nint WParam, LParam; public uint Time; public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo { public int Size, Width, Height; public short Planes, Bits; public int Compression, SizeImage, Xpm, Ypm, Used, Important; }

    [DllImport("user32.dll")] static extern ushort RegisterClassW(ref WndClass wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern nint CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32.dll")] static extern nint DefWindowProcW(nint hwnd, uint msg, nint wp, nint lp);
    [DllImport("user32.dll")] static extern int GetMessageW(out Msg msg, nint hwnd, uint min, uint max);
    [DllImport("user32.dll")] static extern int IsDialogMessageW(nint hwnd, ref Msg msg);
    [DllImport("user32.dll")] static extern int TranslateMessage(ref Msg msg);
    [DllImport("user32.dll")] static extern nint DispatchMessageW(ref Msg msg);
    [DllImport("user32.dll")] static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] static extern int DestroyWindow(nint hwnd);
    [DllImport("user32.dll")] static extern int ShowWindow(nint hwnd, int cmd);
    [DllImport("user32.dll")] static extern int SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] static extern nint SendMessageW(nint hwnd, uint msg, nint wp, nint lp);
    [DllImport("user32.dll")] static extern nint GetDlgItem(nint hwnd, int id);
    [DllImport("user32.dll")] static extern nint SetFocus(nint hwnd);
    [DllImport("user32.dll")] static extern nint GetParent(nint hwnd);
    [DllImport("user32.dll")] static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern int AdjustWindowRectExForDpi(ref Rect r, uint style, int menu, uint ex, uint dpi);
    [DllImport("user32.dll")] static extern nint LoadIconW(nint instance, nint name);
    [DllImport("user32.dll")] static extern nint LoadCursorW(nint instance, nint name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBoxW(nint owner, string text, string caption, uint type);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    static extern nint CreateFontW(int height, int width, int escapement, int orientation, int weight, uint italic, uint underline, uint strikeOut,
        uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitch, string face);
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc, ref BitmapInfo info, uint usage, out nint bits, nint section, uint offset);
    [DllImport("gdi32.dll")] static extern int DeleteObject(nint handle);
    [DllImport("user32.dll")] static extern nint SetTimer(nint hwnd, nint id, uint ms, nint proc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTextW(nint hwnd, string text);
    [DllImport("user32.dll")] static extern int EnableWindow(nint hwnd, int enable);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint GetModuleHandleW(string? name);
    [DllImport("kernel32.dll")] static extern int FreeConsole();

    public static void Show()
    {
        FreeConsole();                                        // the exe is a console program; no window behind the dialog
        var autostart = Autostart();                          // null: task not installed
        var dpi = GetDpiForSystem();
        int Px(int v) => (int)(v * dpi / 96);
        var previewSize = Px(280);
        var previews = new nint[Designs.All.Length];          // rendered when first selected
        var colors = Palettes.Find(Settings.Colors);
        var palette = Palettes.Resolve(colors);
        var chosen = Array.FindIndex(Designs.All, d => d.Id == Designs.Find(Settings.Design).Id);
        nint picture = 0;

        void Preview(int i)
        {
            if (previews[i] == 0) previews[i] = RenderPreview(Designs.All[i], palette, previewSize);
            SendMessageW(picture, 0x172, 0, previews[i]);     // STM_SETIMAGE
        }

        bool? shown = null;                                   // running state on screen
        var waiting = 0;                                      // seconds until a pressed button is usable again
        void ShowState(nint hwnd)
        {
            var on = Settings.IsRunning;
            if (on == shown && (waiting == 0 || --waiting > 0)) return;
            (shown, waiting) = (on, 0);
            SetWindowTextW(GetDlgItem(hwnd, IdStatus), on ? "Display is running" : "Display is stopped");
            SetWindowTextW(GetDlgItem(hwnd, IdStartStop), on ? "Stop" : "Start");
            EnableWindow(GetDlgItem(hwnd, IdStartStop), on || autostart != null ? 1 : 0);
        }

        void Forget()                                         // the previews show old colours or an old picture
        {
            for (var i = 0; i < previews.Length; i++)
            {
                if (previews[i] != 0) DeleteObject(previews[i]);
                previews[i] = 0;
            }
        }

        void Select(int i)
        {
            Preview(chosen = i);
            Settings.Design = Designs.All[i].Id;              // the running tool picks it up within a second
            ShowWindow(GetDlgItem(GetParent(picture), IdColors), Designs.All[i].Id == "gif" ? 0 : 5);     // a GIF has its own colours
        }

        var before = chosen;                                  // every choice shows at once; Cancel goes back to this
        var colorsBefore = colors;
        var ok = false;

        // asked in the background, so that the window opens at once; the button appears when there is something newer
        var check = Update.Possible ? System.Threading.Tasks.Task.Run(Update.Newer) : null;
        System.Threading.Tasks.Task<string>? download = null;
        Update.Release? newer = null;
        void ShowUpdate(nint hwnd)
        {
            var button = GetDlgItem(hwnd, IdUpdate);
            if (check?.IsCompleted == true)
            {
                newer = check.Result;
                check = null;
                if (newer != null)
                {
                    SetWindowTextW(button, $"Update to {newer.Version}");
                    ShowWindow(button, 5);
                }
            }
            if (download?.IsCompleted != true) return;
            var done = download;
            download = null;
            try
            {
                Update.Install(done.GetAwaiter().GetResult());
                ok = true;                                    // keep what was chosen
                DestroyWindow(hwnd);                          // the setup replaces this program
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception)
            {
                MessageBoxW(hwnd, "Not updated.\n" + e.Message, "TT Display", 0x30);
                SetWindowTextW(button, $"Update to {newer!.Version}");
                EnableWindow(button, 1);
            }
        }

        WndProc proc = (hwnd, msg, wp, lp) =>
        {
            if (msg == 0x113) { ShowState(hwnd); ShowUpdate(hwnd); return 0; }  // WM_TIMER
            if (msg == 0x111)                                 // WM_COMMAND
            {
                var id = (int)(wp & 0xFFFF);
                if (id == IdUpdate && newer is { } release && MessageBoxW(hwnd,
                        $"Install version {release.Version}?\n\nDownloads {release.Size / 1048576.0:0} MB from GitHub, asks for admin rights and closes this window.",
                        "TT Display", 0x21) == 1)             // MB_OKCANCEL | MB_ICONQUESTION, IDOK
                {
                    EnableWindow(GetDlgItem(hwnd, IdUpdate), 0);
                    SetWindowTextW(GetDlgItem(hwnd, IdUpdate), "Downloading...");
                    download = System.Threading.Tasks.Task.Run(() => Update.Fetch(release));
                }
                if (id == IdDesigns && (wp >> 16) == 1) Select((int)SendMessageW(lp, 0x188, 0, 0));   // LBN_SELCHANGE, LB_GETCURSEL
                if (id == IdGif && ChooseGif(hwnd))
                {
                    var gif = Array.FindIndex(Designs.All, d => d.Id == "gif");
                    Forget();
                    SendMessageW(GetDlgItem(hwnd, IdDesigns), 0x186, gif, 0);
                    Select(gif);
                }
                if (id == IdColors && (wp >> 16) == 1)        // CBN_SELCHANGE
                {
                    colors = Palettes.All[(int)SendMessageW(lp, 0x147, 0, 0)].Id;   // CB_GETCURSEL
                    palette = Palettes.Resolve(colors);
                    Forget();
                    Preview(chosen);
                    Settings.Colors = colors;
                }
                if (id == IdStartStop)                        // acts at once, not on OK
                {
                    EnableWindow(GetDlgItem(hwnd, IdStartStop), 0);
                    waiting = 6;
                    if (Settings.IsRunning) Settings.RequestStop();
                    else if (Schtasks($"/Run /TN {Task}").Code != 0) MessageBoxW(hwnd, "The task could not be started.", "TT Display", 0x30);
                }
                if (id is IdOk or IdCancel)
                {
                    ok = id == IdOk;
                    if (ok && autostart is { } was)
                    {
                        var wanted = SendMessageW(GetDlgItem(hwnd, IdAutostart), 0xF0, 0, 0) == 1;   // BM_GETCHECK
                        if (wanted != was) SetAutostart(wanted);   // only on OK: it asks for admin rights
                    }
                    DestroyWindow(hwnd);
                }
                return 0;
            }
            if (msg == 0x10) { DestroyWindow(hwnd); return 0; }  // WM_CLOSE
            if (msg == 0x2) { PostQuitMessage(0); return 0; }    // WM_DESTROY
            return DefWindowProcW(hwnd, msg, wp, lp);
        };

        var instance = GetModuleHandleW(null);
        const string cls = "ttdisplay_config";
        var wc = new WndClass { Proc = Marshal.GetFunctionPointerForDelegate(proc), Instance = instance, Icon = LoadIconW(instance, 32512), ClassName = Marshal.StringToHGlobalUni(cls), Cursor = LoadCursorW(0, 32512), Background = 16 };
        RegisterClassW(ref wc);

        const uint style = 0x00C80000;                        // WS_CAPTION | WS_SYSMENU
        int width = 620, height = 430;
        var r = new Rect { Right = Px(width), Bottom = Px(height) };
        AdjustWindowRectExForDpi(ref r, style, 0, 0, dpi);
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        var window = CreateWindowExW(0, cls, "TT Display Settings", style, (GetSystemMetrics(0) - w) / 2, (GetSystemMetrics(1) - h) / 2, w, h, 0, 0, instance, 0);

        var font = CreateFontW(-Px(14), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
        nint Add(string kind, string text, uint extra, int x, int y, int cw, int ch, int id)
        {
            var control = CreateWindowExW(0, kind, text, Child | extra, Px(x), Px(y), Px(cw), Px(ch), window, id, instance, 0);
            SendMessageW(control, 0x30, font, 1);             // WM_SETFONT
            return control;
        }

        picture = Add("STATIC", "", 0xE, 20, 25, 280, 280, 0);    // SS_BITMAP
        Add("STATIC", $"Version {App.Version}", 0, 20, height - 42, 100, 20, 0);
        ShowWindow(Add("BUTTON", "", TabStop | Group, 130, height - 50, 150, 30, IdUpdate), 0);   // hidden until needed
        Add("STATIC", "Design (preview with sample values)", 0, 325, 28, 280, 22, 0);
        // WS_BORDER | WS_VSCROLL | LBS_NOTIFY | LBS_NOINTEGRALHEIGHT
        var list = Add("LISTBOX", "", 0x00800000 | 0x00200000 | 0x1 | 0x100 | TabStop | Group, 325, 55, 280, 195, IdDesigns);
        foreach (var d in Designs.All)
        {
            var name = Marshal.StringToHGlobalUni(d.Name);
            SendMessageW(list, 0x180, 0, name);               // LB_ADDSTRING (copies the text)
            Marshal.FreeHGlobal(name);
        }
        Add("BUTTON", "Choose GIF...", TabStop | Group, 325, 258, 130, 28, IdGif);
        // CBS_DROPDOWNLIST | WS_VSCROLL; the height includes the opened list
        var combo = Add("COMBOBOX", "", 0x3 | 0x00200000 | TabStop | Group, 465, 259, 140, 220, IdColors);
        foreach (var p in Palettes.All)
        {
            var name = Marshal.StringToHGlobalUni(p.Name);
            SendMessageW(combo, 0x143, 0, name);              // CB_ADDSTRING
            Marshal.FreeHGlobal(name);
        }
        SendMessageW(combo, 0x14E, Array.FindIndex(Palettes.All, p => p.Id == colors), 0);   // CB_SETCURSEL
        ShowWindow(combo, Designs.All[chosen].Id == "gif" ? 0 : 5);
        const int below = 297;
        if (autostart is { } on)
        {
            var box = Add("BUTTON", "Start at logon (asks for admin rights)", 0x3 | Group | TabStop, 325, below, 280, 26, IdAutostart);  // BS_AUTOCHECKBOX
            SendMessageW(box, 0xF1, on ? 1 : 0, 0);            // BM_SETCHECK
        }
        else Add("STATIC", "Autostart not installed (tools\\install_task.ps1).", 0, 325, below, 280, 40, 0);
        Add("STATIC", "", 0, 325, height - 93, 170, 22, IdStatus);
        Add("BUTTON", "Stop", TabStop | Group, 510, height - 98, 95, 30, IdStartStop);
        ShowState(window);
        SetTimer(window, 1, 1000, 0);
        Add("BUTTON", "OK", 0x1 | Group | TabStop, 405, height - 50, 95, 30, IdOk);
        Add("BUTTON", "Cancel", TabStop, 510, height - 50, 95, 30, IdCancel);

        SendMessageW(list, 0x186, chosen, 0);                  // LB_SETCURSEL
        Preview(chosen);
        ShowWindow(window, 5);
        SetForegroundWindow(window);
        SetFocus(list);
        while (GetMessageW(out var m, 0, 0, 0) > 0)
            if (IsDialogMessageW(window, ref m) == 0) { TranslateMessage(ref m); DispatchMessageW(ref m); }   // Tab, Enter, Esc
        GC.KeepAlive(proc);
        DeleteObject(font);
        foreach (var bitmap in previews) if (bitmap != 0) DeleteObject(bitmap);
        if (!ok && chosen != before) Settings.Design = Designs.All[before].Id;   // Cancel, Esc or the close button
        if (!ok && colors != colorsBefore) Settings.Colors = colorsBefore;
    }

    /// <summary>A sample frame of the design, cut round like the display, as a GDI bitmap.</summary>
    static nint RenderPreview((string Id, string Name, Func<IDesign> Create) entry, Palette? palette, int size)
    {
        using var design = entry.Create();
        design.Colors = palette;
        using var frame = SKBitmap.Decode(design.Render(62, 34.3, 0, 1.6f, 92).Span);

        var info = new BitmapInfo { Size = 40, Width = size, Height = -size, Planes = 1, Bits = 32 };  // negative: top-down
        var bitmap = CreateDIBSection(0, ref info, 0, out var bits, 0, 0);
        using var surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Opaque), bits, size * 4);
        var canvas = surface.Canvas;
        canvas.Clear(new SKColor(240, 240, 240));               // COLOR_BTNFACE, the window background
        using var circle = new SKPathBuilder();
        circle.AddCircle(size / 2f, size / 2f, size / 2f - 1);
        using var round = circle.Detach();
        canvas.ClipPath(round, antialias: true);
        using var image = SKImage.FromBitmap(frame);
        canvas.DrawImage(image, new SKRect(0, 0, size, size), new SKSamplingOptions(SKCubicResampler.Mitchell));
        canvas.Flush();
        return bitmap;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct OpenFileName
    {
        public int Size; public nint Owner, Instance, Filter, CustomFilter; public int MaxCustomFilter, FilterIndex;
        public nint File; public int MaxFile; public nint FileTitle; public int MaxFileTitle;
        public nint InitialDir, Title; public int Flags; public short FileOffset, FileExtension;
        public nint DefExt, CustData, Hook, TemplateName, Reserved; public int Reserved2, FlagsEx;
    }

    [DllImport("comdlg32.dll")] static extern int GetOpenFileNameW(ref OpenFileName ofn);

    /// <summary>Lets the user pick a GIF and copies it to where the "gif" design looks. Cancel does not undo the copy.</summary>
    static unsafe bool ChooseGif(nint owner)
    {
        var path = stackalloc char[1024];
        path[0] = '\0';
        var ofn = new OpenFileName
        {
            Size = sizeof(OpenFileName), Owner = owner, File = (nint)path, MaxFile = 1024,
            Filter = Marshal.StringToHGlobalUni("GIF images\0*.gif\0"), Title = Marshal.StringToHGlobalUni("Choose a GIF"),
            Flags = 0x80000 | 0x1000 | 0x800 | 0x8,          // explorer style, file and path must exist, keep the directory
        };
        var picked = GetOpenFileNameW(ref ofn) != 0;
        Marshal.FreeHGlobal(ofn.Filter);
        Marshal.FreeHGlobal(ofn.Title);
        if (!picked) return false;

        var error = "";
        try
        {
            var file = new FileInfo(new string(path));
            if (file.Length > 20 * 1024 * 1024) error = "The file is larger than 20 MB.";
            else
            {
                var bytes = File.ReadAllBytes(file.FullName);
                using var data = SKData.CreateCopy(bytes);
                using var codec = SKCodec.Create(data);
                if (codec == null) error = "This is not a readable GIF.";
                else if (codec.Info.Width > 1080 || codec.Info.Height > 1080) error = "The picture is larger than 1080 x 1080 pixels.";
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Settings.GifFile)!);
                    File.WriteAllBytes(Settings.GifFile, bytes);    // new time stamp: the running tool reloads it
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error = e.Message; }
        if (error != "") MessageBoxW(owner, error, "TT Display", 0x30);
        return error == "";
    }

    static (int Code, string Output) Schtasks(string arguments)
    {
        using var p = Process.Start(new ProcessStartInfo("schtasks.exe", arguments) { RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true })!;
        var output = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, output);
    }

    /// <summary>Autostart = the logon trigger of the task. The task itself stays enabled, so Start works.</summary>
    static bool? Autostart()
    {
        var (code, xml) = Schtasks($"/Query /TN {Task} /XML");
        if (code != 0) return null;
        var from = xml.IndexOf("<LogonTrigger>", StringComparison.Ordinal);
        var to = xml.IndexOf("</LogonTrigger>", StringComparison.Ordinal);
        return from >= 0 && to > from && !xml[from..to].Contains("<Enabled>false</Enabled>");
    }

    /// <summary>The task runs with highest privileges, so changing it needs elevation: Windows asks the user.</summary>
    static void SetAutostart(bool on)
    {
        var command = $"$t = Get-ScheduledTask {Task}; $t.Triggers[0].Enabled = ${(on ? "true" : "false")}; Set-ScheduledTask -InputObject $t -ErrorAction Stop";
        var error = "";
        try
        {
            using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -Command \"{command}\"")
                { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })!;
            p.WaitForExit();
            if (p.ExitCode != 0) error = $"PowerShell failed with code {p.ExitCode}.";
        }
        catch (Win32Exception e) { error = e.Message; }       // e.g. UAC prompt declined
        if (error != "") MessageBoxW(0, "Autostart was not changed.\n" + error, "TT Display", 0x30);
    }
}
