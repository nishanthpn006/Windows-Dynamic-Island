using Island.Core.Widgets;
using Island.Platform.Windows.Widgets;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;

namespace Island.App.Island;

/// <summary>
/// Takes readings for the widgets, only while they can be seen. Windows is asked off the UI thread;
/// everything else happens on it.
/// </summary>
internal sealed class WidgetsFeature : IDisposable
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMilliseconds(600);

    private readonly ILogger _logger;
    private readonly GpuReader _gpu = new();
    private readonly BatteryReader _battery = new();
    private readonly NetworkReader _network = new();
    private readonly ClockTicker _clock;
    private bool _pillClock;
    private NetworkSample? _previousNetwork;
    private readonly DispatcherQueueTimer _timer;
    private readonly Dictionary<long, SampleHistory> _gpuHistory = [];
    private CpuTimes? _previousCpu;
    private long _previousAt;
    private bool _live, _sampling, _failed;

    public WidgetsFeature(ILogger logger, DispatcherQueue queue)
    {
        _logger = logger;
        // Followed all the time: the collapsed pill warns about a low battery.
        Battery = BatteryReader.Read();
        _battery.Changed += () => queue.TryEnqueue(() =>
        {
            Battery = BatteryReader.Read();
            Updated?.Invoke();
        });
        _battery.Start();
        _clock = new ClockTicker(queue);
        _clock.Tick += () => Updated?.Invoke();
        _timer = queue.CreateTimer();
        _timer.Tick += (_, _) => Sample();
    }

    public event Action? Updated;

    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(2);
    public ClockFormat ClockFormat { get; set; }
    public bool ShowSeconds { get; set; }

    public BatteryReading? Battery { get; private set; }
    public NetworkSample? Connection { get; private set; }
    public NetworkSpeed? Speed { get; private set; }
    public double? Cpu { get; private set; }
    public MemoryReading? Memory { get; private set; }
    public IReadOnlyList<GpuReading> Gpus { get; private set; } = [];
    public SampleHistory CpuHistory { get; } = new();
    public SampleHistory MemoryHistory { get; } = new();

    public IReadOnlyCollection<double> GpuHistory(long luid) =>
        _gpuHistory.TryGetValue(luid, out var history) ? history.Values : [];

    /// <summary>The collapsed pill is showing the time.</summary>
    public void SetPillClock(bool shown)
    {
        if (shown == _pillClock)
            return;
        _pillClock = shown;
        RunClock();
        if (shown)
            Updated?.Invoke(); // it may have been away for a while
    }

    private void RunClock() => _clock.Run(_live || _pillClock, _live && ShowSeconds);

    public void SetLive(bool live)
    {
        if (live == _live)
            return;
        _live = live;
        _logger.LogInformation("widgets sampling={Sampling}", live);
        RunClock();
        if (live)
        {
            // The first load needs two readings, so the second comes quickly.
            _timer.Interval = FirstDelay;
            _timer.Start();
            Sample();
            return;
        }

        _timer.Stop();
        (_previousCpu, Cpu, Memory, Gpus) = (null, null, null, []);
        (_previousNetwork, Connection, Speed) = (null, null, null);
        CpuHistory.Clear();
        MemoryHistory.Clear();
        _gpuHistory.Clear();
        Task.Run(_gpu.Close);
    }

    public void Dispose()
    {
        _live = false;
        _timer.Stop();
        _battery.Dispose();
        _gpu.Dispose();
        _network.Dispose();
        _clock.Run(false, false);
    }

    private async void Sample()
    {
        if (_sampling || !_live)
            return;
        _sampling = true;
        try
        {
            var (cpu, memory, gpus, connection) = await Task.Run(() =>
                (CpuMemoryReader.ReadCpu(), CpuMemoryReader.ReadMemory(), _gpu.Read(), _network.Read()));
            if (!_live)
            {
                _gpu.Close(); // the read may have reopened the counters
                return;
            }

            long now = Environment.TickCount64;
            if (now - _previousAt > 30_000)
                _previousCpu = null; // the PC slept; an average over that means nothing
            (Cpu, _previousCpu, _previousAt) = (cpu is null ? null : Metrics.Cpu(_previousCpu, cpu), cpu, now);
            (Memory, Gpus) = (memory, gpus);
            (Speed, _previousNetwork, Connection) = (Network.Speed(_previousNetwork, connection), connection, connection);
            CpuHistory.Add(Cpu);
            MemoryHistory.Add(memory?.Percent);
            foreach (var gpu in gpus)
            {
                if (!_gpuHistory.TryGetValue(gpu.Luid, out var history))
                    _gpuHistory[gpu.Luid] = history = new();
                history.Add(gpu.Percent);
            }
            if (_timer.Interval != Interval)
                _timer.Interval = Interval;
            Updated?.Invoke();
        }
        catch (Exception e)
        {
            // A broken counter must not take the island down; say so once.
            if (!_failed)
                _logger.LogError(e, "widget readings failed");
            _failed = true;
        }
        finally
        {
            _sampling = false;
        }
    }
}
