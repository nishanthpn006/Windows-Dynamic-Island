using Island.Core.Weather;

namespace Island.Core.Widgets;

/// <summary>Null <see cref="Items"/> means the default widgets in their default order.</summary>
public sealed record WidgetSettings(
    IReadOnlyList<WidgetItem>? Items = null,
    bool MonitoringEnabled = true,
    int RefreshSeconds = 2,
    bool Graphs = true,
    string? GpuName = null,
    SpeedUnit SpeedUnit = SpeedUnit.Auto,
    ClockFormat ClockFormat = ClockFormat.System,
    bool Seconds = false,
    bool ClockInPill = true,
    bool BatteryWarning = true,
    Place? Place = null,
    int WeatherMinutes = 30)
{
    /// <summary>The widgets to draw, in order. Only these are measured.</summary>
    public IReadOnlyList<WidgetItem> Visible() =>
        [.. WidgetList.Normalize(Items).Where(i => i.Enabled
            && (MonitoringEnabled || i.Kind is not (WidgetKind.Cpu or WidgetKind.Memory or WidgetKind.Gpu)))];

    public WidgetSettings Clamp() => this with
    {
        Items = Items is null ? null : WidgetList.Normalize(Items),
        RefreshSeconds = Math.Clamp(RefreshSeconds, 1, 10),
        WeatherMinutes = Math.Clamp(WeatherMinutes, 15, 180),
    };
}
