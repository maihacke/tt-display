# Spec S7: how much does the picture change between two frames when the CPU temperature changes by 1 degree?
import os, shutil, glob, subprocess
B = os.path.join(os.environ["TEMP"], "ttdisplay-jumptest"); shutil.rmtree(B, ignore_errors=True); os.makedirs(B)
for f in glob.glob("src/*.cs") + ["src/ttdisplay.csproj", "src/app.manifest", "src/app.ico"]: shutil.copy(f, B)
p = open(B + "/Program.cs", encoding="utf8").read()
p = p[:p.index("// --design fixes")] + '''double Diff(double warmer)
{
    using var silk = new Silk();
    SkiaSharp.SKBitmap Frame(double cpu, float t) => SkiaSharp.SKBitmap.Decode(silk.Render(cpu, 30, 0, t, 95).ToArray());
    using var a = Frame(70, 600f); using var b = Frame(70 + warmer, 600.05f);      // after 10 minutes, next frame
    var x = a.Bytes; var y = b.Bytes; double sum = 0;
    for (var i = 0; i < x.Length; i++) sum += Math.Abs(x[i] - y[i]);
    return sum / x.Length;
}
Console.WriteLine($"mean pixel change to next frame: same temperature {Diff(0):0.0}, +0.4 degrees {Diff(0.4):0.0}");
'''
open(B + "/Program.cs", "w", encoding="utf8").write(p)
r = subprocess.run([r"C:\Program Files\dotnet\dotnet.exe", "run", "-c", "Release", "-p:PublishAot=false"], cwd=B, capture_output=True, text=True)
print("\n".join(l for l in r.stdout.splitlines() if "pixel" in l or " error " in l) or r.stdout[-1500:])
