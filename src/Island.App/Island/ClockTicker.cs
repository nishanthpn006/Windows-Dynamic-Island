using System.Globalization;
using Island.Core.Widgets;
using Microsoft.UI.Dispatching;

namespace Island.App.Island;

/// <summary>Fires when what a clock shows is about to change, and only while someone wants it.</summary>
internal sealed class ClockTicker
{
    private readonly DispatcherQueueTimer _timer;
    private bool _running, _seconds;

    public ClockTicker(DispatcherQueue queue)
    {
        _timer = queue.CreateTimer();
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) =>
        {
            // A changed time zone or region is picked up here, without listening for it.
            TimeZoneInfo.ClearCachedData();
            CultureInfo.CurrentCulture.ClearCachedData();
            Schedule();
            Tick?.Invoke();
        };
    }

    public event Action? Tick;

    public void Run(bool running, bool seconds)
    {
        if (running == _running && seconds == _seconds)
            return;
        (_running, _seconds) = (running, seconds);
        _timer.Stop();
        if (running)
            Schedule();
    }

    private void Schedule()
    {
        _timer.Interval = ClockText.UntilNextTick(DateTime.Now, _seconds);
        _timer.Start();
    }
}
