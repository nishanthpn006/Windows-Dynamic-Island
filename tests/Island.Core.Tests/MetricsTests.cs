using Island.Core.Widgets;

namespace Island.Core.Tests;

public class MetricsTests
{
    private const ulong Second = 10_000_000; // FILETIME units

    [Fact]
    public void Cpu_is_the_share_of_time_not_idle()
    {
        var before = new CpuTimes(Idle: 0, Kernel: 0, User: 0);
        var after = new CpuTimes(Idle: Second, Kernel: 3 * Second, User: Second); // kernel includes idle
        Assert.Equal(75, Metrics.Cpu(before, after));
    }

    [Fact]
    public void Cpu_is_unknown_without_an_earlier_reading() =>
        Assert.Null(Metrics.Cpu(null, new CpuTimes(1, 2, 3)));

    [Theory]
    [InlineData(5, 5, 5)] // no time passed
    [InlineData(1, 1, 1)] // counters went backwards
    [InlineData(100, 6, 6)] // more idle than elapsed
    public void Cpu_is_unknown_for_counters_that_make_no_sense(int idle, int kernel, int user) =>
        Assert.Null(Metrics.Cpu(new CpuTimes(5, 5, 5), new CpuTimes((ulong)idle, (ulong)kernel, (ulong)user)));

    [Fact]
    public void Memory_reports_used_and_percentage()
    {
        var memory = new MemoryReading(Total: 16000, Available: 4000);
        Assert.Equal(12000ul, memory.Used);
        Assert.Equal(75, memory.Percent);
    }

    [Fact]
    public void Memory_without_a_total_is_zero_used_and_unknown_percentage()
    {
        var memory = new MemoryReading(0, 0);
        Assert.Equal(0ul, memory.Used);
        Assert.Null(memory.Percent);
    }

    [Fact]
    public void Gpu_load_is_the_busiest_engine_of_that_adapter_summed_over_processes()
    {
        GpuEngineSample[] samples =
        [
            new(1, "eng_0_engtype_3D", 20), new(1, "eng_0_engtype_3D", 30), // two processes
            new(1, "eng_1_engtype_Copy", 40), new(2, "eng_0_engtype_3D", 90),
        ];
        Assert.Equal(50, Metrics.Gpu(1, samples));
        Assert.Equal(90, Metrics.Gpu(2, samples));
    }

    [Fact]
    public void Gpu_load_is_capped_and_unknown_without_counters()
    {
        Assert.Equal(100, Metrics.Gpu(1, [new(1, "a", 70), new(1, "a", 70)]));
        Assert.Null(Metrics.Gpu(3, [new(1, "a", 70)]));
        Assert.Null(Metrics.Gpu(3, []));
    }

    [Theory]
    [InlineData("pid_42_luid_0x00000000_0x0000F8CA_phys_0_eng_3_engtype_3D", 0xF8CAL, "phys_0_eng_3_engtype_3D")]
    [InlineData("luid_0x00000001_0x00000002_phys_0", 0x100000002L, "phys_0")]
    public void Gpu_counter_names_give_the_adapter_and_engine(string name, long luid, string engine)
    {
        Assert.True(Metrics.TryParseGpuInstance(name, out long actualLuid, out string actualEngine));
        Assert.Equal((luid, engine), (actualLuid, actualEngine));
    }

    [Theory]
    [InlineData("")]
    [InlineData("_Total")]
    [InlineData("pid_1_luid_0xZZ_0x1_phys_0")]
    public void Other_counter_names_are_ignored(string name) =>
        Assert.False(Metrics.TryParseGpuInstance(name, out _, out _));

    [Fact]
    public void History_keeps_only_the_newest_values()
    {
        var history = new SampleHistory(3);
        foreach (double value in new double[] { 1, 2, 3, 4 })
            history.Add(value);
        Assert.Equal([2, 3, 4], history.Values);
    }

    [Fact]
    public void History_skips_unknown_values_and_can_be_emptied()
    {
        var history = new SampleHistory();
        history.Add(null);
        history.Add(7);
        Assert.Equal([7], history.Values);
        history.Clear();
        Assert.Empty(history.Values);
    }

    [Fact]
    public void A_sparkline_fills_its_width_even_before_the_history_is_full()
    {
        var history = new SampleHistory();
        history.Add(0);
        Assert.Empty(history.Plot(90, 12));
        history.Add(75);
        Assert.Equal([(0d, 12d), (90d, 3d)], history.Plot(90, 12));
        history.Add(100);
        Assert.Equal([(0d, 12d), (60d, 3d), (120d, 0d)], history.Plot(120, 12));
    }

    [Fact]
    public void A_gap_breaks_the_trace_instead_of_joining_unrelated_samples()
    {
        var history = new SampleHistory();
        history.Add(10);
        history.Add(null);
        history.Add(90);
        Assert.Empty(history.Plot(80, 10));
    }

    [Theory]
    [InlineData(0u, null)]
    [InlineData(uint.MaxValue, null)]
    [InlineData(435u, 43.5)]
    public void Driver_temperature_is_in_tenths_of_a_degree_or_unavailable(uint raw, double? expected) =>
        Assert.Equal(expected, Metrics.GpuCelsius(raw));
}
