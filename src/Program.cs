using System.Diagnostics;
using System.Runtime.InteropServices;
using TtDisplay;

// options: --rotate 180 --fps 20 --quality 80 --brightness 100 --no-cpu --seconds N --preview file.jpg --design id --colors id
// --config shows the settings dialog and exits, --version prints the version, --log file writes output there (no window)
if (args.Contains("--version")) { Console.WriteLine(App.Version); return; }
Settings.Migrate();
if (args.Contains("--config")) { ConfigDialog.Show(); return; }
string? Opt(string name) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
int rotate = int.Parse(Opt("--rotate") ?? "180"), quality = int.Parse(Opt("--quality") ?? "80"),
    brightness = int.Parse(Opt("--brightness") ?? "100"), fps = int.Parse(Opt("--fps") ?? "20"),
    seconds = int.Parse(Opt("--seconds") ?? "0");

if (Opt("--log") is { } logFile)                     // used by the installed task: no console window, no wrapper script
{
    FreeConsole();
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(logFile))!);
    var writer = TextWriter.Synchronized(new StreamWriter(new FileStream(logFile, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true });
    Console.SetOut(writer);
    Console.SetError(writer);
}
Console.WriteLine($"ttdisplay {App.Version}");
[DllImport("kernel32.dll")] static extern int FreeConsole();

// A late frame is visible as a jump. Task Scheduler starts us below normal and games often run high, so the
// tool (about 3 % CPU, mostly sleeping) runs at high priority with the frame loop first (ADR 0008).
System.Diagnostics.Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
Thread.CurrentThread.Priority = ThreadPriority.Highest;

// --design fixes the design; without it the settings file decides, also while running
var fixedDesign = Opt("--design");
var current = Designs.Find(fixedDesign ?? Settings.Design).Id;
var wanted = current;
var gifTime = File.GetLastWriteTimeUtc(Settings.GifFile);
var gifChanged = false;
var design = Designs.Find(current).Create();
var fixedColors = Opt("--colors");
var colorsId = Palettes.Find(fixedColors ?? Settings.Colors);
var palette = Palettes.Resolve(colorsId);            // read by the sensor thread, applied by the drawing thread
var applied = palette;
design.Colors = palette;
if (Opt("--preview") is { } file)
{
    File.WriteAllBytes(file, design.Render(62, 34.3, 0, 1.6f, 92).ToArray());
    return;
}

using var running = Settings.MarkRunning();
Settings.TakeStopRequest();                      // forget a request made while nothing was running
using var display = new Display();              // opened by Connect()

CpuSensor? cpuSensor = null;
if (!args.Contains("--no-cpu"))
{
    try { cpuSensor = new CpuSensor(); }
    catch (Exception e) { Console.Error.WriteLine($"CPU sensor unavailable: {e.Message}"); }
}

double? cpu = null, liquid = null;
using var stop = new CancellationTokenSource();
var paused = false;
var resumed = false;
void Dark() { paused = true; display.SetBrightness(0); }

Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
using var onTerm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx => { ctx.Cancel = true; Dark(); stop.Cancel(); });
using var onClose = PosixSignalRegistration.Create(PosixSignal.SIGHUP, ctx => { ctx.Cancel = true; Dark(); stop.Cancel(); });
using var power = new PowerWatcher(Dark, () => resumed = true);
var session = new SessionWatcher(Dark);

// Opens the display and starts the stream. Unplugged or not there yet: waits for it, until asked to stop.
void Connect()
{
    var waiting = false;
    while (!stop.IsCancellationRequested)
    {
        try
        {
            display.Reopen();
            display.StartStream(brightness);
            if (waiting) Console.WriteLine($"{DateTime.Now:HH:mm:ss}  display connected");
            return;
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException)
        {
            if (!waiting) Console.WriteLine($"{DateTime.Now:HH:mm:ss}  waiting for the display: {e.Message}");
            waiting = true;
        }
        if (Settings.TakeStopRequest()) stop.Cancel();
        else stop.Token.WaitHandle.WaitOne(2000);
    }
}
Connect();

var sensors = new Thread(() =>
{
    while (!stop.IsCancellationRequested)
    {
        try                                          // one failed poll must not end the program
        {
            if (!paused)
            {
                display.SetBrightness(brightness);   // keep-alive, as TT RGB Plus does
                liquid = display.LiquidTemp();
                cpu = cpuSensor?.Read();
                if (fixedDesign == null) wanted = Designs.Find(Settings.Design).Id;
                var stamp = File.GetLastWriteTimeUtc(Settings.GifFile);
                if (stamp != gifTime) (gifTime, gifChanged) = (stamp, true);
                var id = fixedColors == null ? Palettes.Find(Settings.Colors) : colorsId;
                if (id != colorsId) (colorsId, palette) = (id, Palettes.Resolve(id));
            }
            if (Settings.TakeStopRequest()) stop.Cancel();   // "Stop" in the config dialog
        }
        catch (Exception e) { Console.Error.WriteLine($"sensor poll failed: {e.Message}"); }
        stop.Token.WaitHandle.WaitOne(1000);
    }
}) { IsBackground = true };
sensors.Start();

var acks = 0;
var sent = 0;
new Thread(() => { while (!stop.IsCancellationRequested) if (display.ReadAck()) Interlocked.Increment(ref acks); }) { IsBackground = true }.Start();

var clock = Stopwatch.StartNew();
var report = TimeSpan.Zero;
var lastFrame = TimeSpan.Zero;
double maxGap = 0, maxRender = 0, maxSend = 0;
var reportSent = 0;
void Report()
{
    var secs = (clock.Elapsed - report).TotalSeconds;
    var got = Interlocked.Exchange(ref acks, 0);
    Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {(sent - reportSent) / secs:0.0} fps  {got / secs:0.0} acks/s  max gap {maxGap:0} ms (render {maxRender:0}, send {maxSend:0})  cpu={cpu:0.0}  liquid={liquid:0.00}");
    (report, reportSent, maxGap, maxRender, maxSend) = (clock.Elapsed, sent, 0, 0, 0);
}
var next = TimeSpan.Zero;
var step = TimeSpan.FromSeconds(1.0 / fps);
while (!stop.IsCancellationRequested && (seconds == 0 || clock.Elapsed.TotalSeconds < seconds))
{
    if (resumed) { Thread.Sleep(2000); Connect(); resumed = paused = false; }
    if (paused) { Thread.Sleep(200); continue; }
    if (wanted != current || (gifChanged && current == "gif"))   // switched here, on the only thread that draws
    {
        gifChanged = false;
        design.Dispose();
        current = wanted;
        design = Designs.Find(current).Create();
        design.Colors = applied = palette;
        Console.WriteLine($"{DateTime.Now:HH:mm:ss}  design {current}");
    }
    if (palette != applied) design.Colors = applied = palette;
    try
    {
        var t0 = clock.Elapsed;
        var jpeg = design.Render(cpu, liquid, rotate, (float)t0.TotalSeconds, quality);
        var t1 = clock.Elapsed;
        display.SendJpeg(jpeg.Span);
        maxRender = Math.Max(maxRender, (t1 - t0).TotalMilliseconds);
        maxSend = Math.Max(maxSend, (clock.Elapsed - t1).TotalMilliseconds);
    }
    catch (Exception e) when (e is IOException or TimeoutException or ObjectDisposedException)
    {
        Console.WriteLine($"{DateTime.Now:HH:mm:ss}  write failed, reconnecting: {e.Message}");
        Connect(); continue;
    }
    sent++;
    maxGap = Math.Max(maxGap, (clock.Elapsed - lastFrame).TotalMilliseconds);
    lastFrame = clock.Elapsed;
    if ((clock.Elapsed - report).TotalSeconds >= 5) Report();
    next += step;
    var wait = next - clock.Elapsed;
    if (wait > TimeSpan.Zero) Thread.Sleep(wait); else next = clock.Elapsed;
}

Report();
stop.Cancel();
sensors.Join(2000);
design.Dispose();
Dark();
cpuSensor?.Dispose();
GC.KeepAlive(session);
