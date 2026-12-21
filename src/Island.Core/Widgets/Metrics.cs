using System.Globalization;
using System.Text.RegularExpressions;

namespace Island.Core.Widgets;

/// <summary>Processor times since boot, in FILETIME units. Kernel time includes idle time.</summary>
public sealed record CpuTimes(ulong Idle, ulong Kernel, ulong User);

public sealed record MemoryReading(ulong Total, ulong Available)
{
    public ulong Used => Total > Available ? Total - Available : 0;
    public double? Percent => Total == 0 ? null : 100.0 * Used / Total;
}

/// <summary>One process's use of one engine of one graphics adapter.</summary>
public sealed record GpuEngineSample(long Luid, string Engine, double Percent);

/// <summary>Null means Windows would not say.</summary>
public sealed record GpuReading(long Luid, string Name, double? Percent, ulong? DedicatedUsed, ulong? DedicatedTotal,
    double? Celsius = null);

/// <summary>Arithmetic on readings. A value that cannot be worked out is null, never a guess.</summary>
public static partial class Metrics
{
    // WDDM reports tenths of a degree. Ignore missing sensors and implausible driver values.
    public static double? GpuCelsius(uint tenths) => tenths is > 0 and <= 1500 ? tenths / 10.0 : null;

    public static double? Cpu(CpuTimes? previous, CpuTimes current)
    {
        if (previous is null || current.Idle < previous.Idle
            || current.Kernel < previous.Kernel || current.User < previous.User)
            return null;
        ulong total = current.Kernel - previous.Kernel + (current.User - previous.User);
        ulong idle = current.Idle - previous.Idle;
        return total == 0 || idle > total ? null : 100.0 * (total - idle) / total;
    }

    /// <summary>As Task Manager does: each engine summed over processes, then the busiest one.</summary>
    public static double? Gpu(long luid, IEnumerable<GpuEngineSample> samples)
    {
        var engines = samples.Where(s => s.Luid == luid)
            .GroupBy(s => s.Engine)
            .Select(engine => engine.Sum(s => s.Percent))
            .ToList();
        return engines.Count == 0 ? null : Math.Clamp(engines.Max(), 0, 100);
    }

    /// <summary>Reads names such as <c>pid_4_luid_0x0_0xF8CA_phys_0_eng_3_engtype_3D</c>.</summary>
    public static bool TryParseGpuInstance(string name, out long luid, out string engine)
    {
        var match = GpuInstance().Match(name);
        luid = match.Success ? (Hex(match.Groups[1].Value) << 32) | Hex(match.Groups[2].Value) : 0;
        engine = match.Success ? match.Groups[3].Value : "";
        return match.Success;

        static long Hex(string text) => long.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex("luid_0x([0-9A-Fa-f]{1,8})_0x([0-9A-Fa-f]{1,8})_(phys_.+)$")]
    private static partial Regex GpuInstance();
}
