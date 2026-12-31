using System.IO.MemoryMappedFiles;

namespace Gyro2stick;

internal readonly record struct FrameSample(uint Pid, uint End, double Fps);

internal static class RtssFrames
{
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static FrameSample? Current(uint pid)
    {
        if (pid == 0) return null;
        try
        {
            using var memory = MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2", MemoryMappedFileRights.Read);
            using var view = memory.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            return Read(view, pid, unchecked((uint)Environment.TickCount64));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    // RTSSSharedMemory.h v2: variable stride, fixed prefix (PID, MAX_PATH name, flags, sample).
    internal static FrameSample? Read(UnmanagedMemoryAccessor view, uint pid, uint now)
    {
        if (pid == 0 || view.Capacity < 20 || view.ReadUInt32(0) != 0x52545353 ||
            view.ReadUInt32(4) >> 16 != 2) return null;
        long stride = view.ReadUInt32(8), start = view.ReadUInt32(12), count = view.ReadUInt32(16);
        if (stride < 280 || start < 20 || count > 4096 || start + count * stride > view.Capacity) return null;
        for (long i = 0; i < count; i++)
        {
            long pos = start + stride * i;
            if (view.ReadUInt32(pos) != pid) continue;
            uint end = view.ReadUInt32(pos + 272);
            uint duration = unchecked(end - view.ReadUInt32(pos + 268));
            uint frames = view.ReadUInt32(pos + 276);
            if (duration is < 100 or > 3000 || unchecked(now - end) > 2500 ||
                end != view.ReadUInt32(pos + 272) || pid != view.ReadUInt32(pos)) return null;
            double fps = 1000.0 * frames / duration;
            return fps is >= 1 and <= 2000 ? new FrameSample(pid, end, fps) : null;
        }
        return null;
    }
}

internal sealed class AutoTdp
{
    int _watts, _target, _limit, _low, _steady;
    uint _pid, _end;

    public void Reset() => _pid = 0;

    // A null result pauses all writes, including periodic refreshes.
    public int? Update(int target, int ceiling, FrameSample? reading)
    {
        if (target <= 0 || reading is not FrameSample sample)
        {
            Reset();
            return null;
        }
        ceiling = Math.Clamp(ceiling, 5, 30);
        if (_pid != sample.Pid || target != _target || ceiling != _limit)
        {
            (_pid, _target, _limit) = (sample.Pid, target, ceiling);
            _watts = ceiling;
            _low = _steady = 0;
        }
        else if (_end == sample.End) return _watts;
        _end = sample.End;

        // Probe downward even with a frame cap. Recover more quickly after a sustained miss.
        _low = sample.Fps < target - 2 ? _low + 1 : 0;
        _steady = sample.Fps >= target - 0.5 ? _steady + 1 : 0;
        if (_low >= 2)
        {
            _watts = Math.Min(ceiling, _watts + (sample.Fps < target - 5 ? 2 : 1));
            _low = 0;
        }
        if (_steady >= 6)
        {
            _watts = Math.Max(5, _watts - 1);
            _steady = 0;
        }
        return _watts;
    }
}
