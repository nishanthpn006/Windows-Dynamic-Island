namespace Island.Core.Controls;

/// <summary>The three power modes Windows offers in Settings.</summary>
public enum PowerMode { Saver, Balanced, Performance }

public static class PowerModes
{
    private static readonly Guid Efficiency = new("961cc777-2547-4f9d-8174-7d86181b8a7a");
    private static readonly Guid Performance = new("ded574b5-45a0-4f42-8737-46345c09c238");

    public static Guid IdOf(PowerMode mode) =>
        mode == PowerMode.Saver ? Efficiency : mode == PowerMode.Performance ? Performance : Guid.Empty;

    /// <summary>From the mode chosen in Settings; the battery saver overrides it while it is on.</summary>
    public static PowerMode? From(Guid chosen, bool saverOn) =>
        saverOn || chosen == Efficiency ? PowerMode.Saver
        : chosen == Performance ? PowerMode.Performance
        : chosen == Guid.Empty ? PowerMode.Balanced
        : null;
}

/// <summary>Volume and mute of the default output.</summary>
public sealed record AudioState(int Volume, bool Muted);

public static class Percent
{
    public static int From(double value) => double.IsNaN(value) ? 0 : (int)Math.Round(Math.Clamp(value, 0, 100));
}

/// <summary>One send at a time; of the values asked for meanwhile only the last is sent.</summary>
public sealed class LatestSender(Func<int, Task> send)
{
    private int? _wanted;

    public async Task Send(int value)
    {
        bool busy = _wanted is not null;
        _wanted = value;
        if (busy)
            return;

        try
        {
            int sent;
            do
            {
                sent = _wanted.Value;
                await send(sent);
            }
            while (_wanted != sent);
        }
        finally
        {
            _wanted = null;
        }
    }
}

/// <summary>What a switch says: what is being tried, else what Windows reports.</summary>
public static class SwitchText
{
    public static string For(bool? on, bool? turning) => turning is { } wanted
        ? wanted ? "Turning on…" : "Turning off…"
        : on is { } now ? now ? "On" : "Off" : "Unavailable";
}
