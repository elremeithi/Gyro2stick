using System.IO.MemoryMappedFiles;
using Gyro2stick;

int checks = 0;
void Check(bool passed, string scenario)
{
    if (!passed) throw new Exception(scenario);
    checks++;
}

const string cpu = "AMD Ryzen 7 6800U with Radeon Graphics";
string win = HardwareSupport.Name("GPD", "G1618-04");
string max = HardwareSupport.Name("GPD", "g1619-04");
Check(win == "GPD Win 4" && max == "GPD Win Max 2", "GPD models");
Check(HardwareSupport.SupportsPower(cpu), "6800U");
Check(!HardwareSupport.SupportsPower("AMD Ryzen 7 7840U"), "unsupported APU");
Check(HardwareSupport.SupportsFan(win, cpu) && !HardwareSupport.SupportsFan(max, cpu), "EC isolation");
Check(HardwareSupport.Name("Other", "G1618-04") == "Built-in", "manufacturer");

using var file = MemoryMappedFile.CreateNew(null, 1024);
using var view = file.CreateViewAccessor();
view.Write(0, 0x52545353);
view.Write(4, 0x20015);
view.Write(8, 400);
view.Write(12, 64);
view.Write(16, 2);
const int pos = 464;
view.Write(pos, 42);
view.Write(pos + 268, 500);
view.Write(pos + 272, 1500);
view.Write(pos + 276, 45);
Check(RtssFrames.Read(view, 42, 1600)?.Fps == 45, "foreground FPS");
Check(RtssFrames.Read(view, 41, 1600) == null, "background ignored");
Check(RtssFrames.Read(view, 42, 4500) == null, "stale sample");
view.Write(pos + 268, 1500);
Check(RtssFrames.Read(view, 42, 1600) == null, "zero duration");
view.Write(pos + 268, -500);
view.Write(pos + 272, 500);
Check(RtssFrames.Read(view, 42, 510)?.Fps == 45, "timer rollover");
view.Write(16, uint.MaxValue);
Check(RtssFrames.Read(view, 42, 510) == null, "invalid table size");

foreach (int target in new[] { 30, 45, 60 })
{
    var auto = new AutoTdp();
    uint time = 0;
    int? Feed(double fps) => auto.Update(target, 12, new FrameSample(42, ++time, fps));
    Check(Feed(target) == 12, "initial ceiling");
    for (int i = 0; i < 8; i++)
        Check(auto.Update(target, 12, new FrameSample(42, time, target)) == 12, "duplicate");
    for (int i = 0; i < 4; i++) Feed(target);
    Check(Feed(target) == 11, "capped FPS probe");
    Check(Feed(target - 4) == 11 && Feed(target - 4) == 12, "sustained miss");
    for (int i = 0; i < 60; i++) Feed(target + 2);
    Check(Feed(target) == 5, "floor");
    Check(Feed(target - 10) == 5 && Feed(target - 10) == 7, "fast recovery");
    Check(auto.Update(target, 12, new FrameSample(43, ++time, target)) == 12, "process switch");
    Check(auto.Update(target, 12, null) == null, "missing telemetry");
    Check(auto.Update(0, 12, new FrameSample(43, ++time, target)) == null, "off");
}
Console.WriteLine($"{checks} checks passed");
