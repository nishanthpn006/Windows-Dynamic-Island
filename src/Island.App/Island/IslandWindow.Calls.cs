using Island.Core.Calls;
using Island.Core.Display;
using Island.Platform.Windows.Calls;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;

namespace Island.App.Island;

/// <summary>Watches for a call and shows its pill.</summary>
public sealed partial class IslandWindow
{
    private readonly CallTracker _calls = new();
    private DispatcherQueueTimer? _callWatch;
    private CallWindow? _callPill;
    private bool _readingCalls;

    private void WatchCalls()
    {
        // --test-call and --test-ring make up a call, so the pill can be looked at without one.
        Func<(IReadOnlyList<AudioUse> Uses, CallScreen? Screen)> read = Environment.GetCommandLineArgs().Contains("--test-call")
            ? () => ([], new CallScreen(CallTracker.PhoneLink, "Test Caller"))
            : Environment.GetCommandLineArgs().Contains("--test-ring")
            ? () => ([], new CallScreen("WhatsApp", null, Ringing: true))
            : () => (CallAudio.Read(), CallScreens.Read());

        _callWatch = DispatcherQueue.CreateTimer();
        _callWatch.Interval = TimeSpan.FromSeconds(1);
        _callWatch.Tick += async (_, _) =>
        {
            if (_readingCalls)
                return;
            _readingCalls = true;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var (uses, screen) = await Task.Run(read);
            if (watch.ElapsedMilliseconds > 1000)
                _logger.LogWarning("call check took {Milliseconds} ms", watch.ElapsedMilliseconds);
            _readingCalls = false;
            if (!_callWatch.IsRunning)
                return; // the window closed while reading
            if (_calls.Observe(uses, screen))
                ShowCall();
            _callPill?.Tick(DateTimeOffset.UtcNow);
        };
        _callWatch.Start();
    }

    private void ShowCall()
    {
        _logger.LogInformation("call={Call} ringing={Ringing}", _calls.Current?.App ?? "none", _calls.Current?.Ringing == true); // never the caller's name
        if (_calls.Current is not { } call)
            _callPill?.End();
        else
        {
            if (_callPill is null)
            {
                _callPill = new CallWindow(() => DisplayPlacement.Choose(_displays.Displays, _settings), IslandClearance);
                _callPill.EndTried += outcome => _logger.LogInformation("call button: {Outcome}", outcome);
                _callPill.Apply(_settings);
                _callPill.Suppress(_suppressed);
            }
            _callPill.Show(call);
            _callPill.Tick(DateTimeOffset.UtcNow);
        }
        _floating?.Reposition();
        _powerPill?.Reposition();
    }

    /// <summary>How far down an open island reaches, in DIPs; nothing when it is closed.</summary>
    private double IslandClearance() => _controller.Expanded
        ? _settings.VerticalOffset + Body.ExpandedHeight * _settings.SizePercent / 100.0 + 12
        : 0;

    private void StopCalls()
    {
        _callWatch?.Stop();
        _callPill?.Close();
    }
}
