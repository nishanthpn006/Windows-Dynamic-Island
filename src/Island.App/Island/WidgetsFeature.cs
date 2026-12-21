using Island.Core.Weather;
using Island.Core.Widgets;
using Island.Platform.Windows.Widgets;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;

namespace Island.App.Island;

/// <summary>
/// Takes readings for the widgets that are shown, only while they can be seen. Windows is asked off the
/// UI thread; everything else happens on it. Only the weather goes online.
/// </summary>
internal sealed class WidgetsFeature : IDisposable
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMilliseconds(600);

    private readonly ILogger _logger;
    private readonly DispatcherQueueTimer _timer;
    private readonly ClockTicker _clock;
    private readonly GpuReader _gpu = new();
    private readonly NetworkReader _network = new();
    private readonly BatteryReader _battery = new();
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly WeatherService _weather;
    private readonly Dictionary<long, SampleHistory> _gpuHistory = [];
    private CancellationTokenSource? _fetch;
    private CpuTimes? _previousCpu;
    private NetworkSample? _previousNetwork;
    private long _previousAt;
    private bool _live, _sampling, _fetching, _failed;

    public WidgetsFeature(string dataDirectory, ILogger logger, DispatcherQueue queue)
    {
        _logger = logger;
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("WindowsDynamicIsland");
        _weather = new WeatherService(_http, Path.Combine(dataDirectory, "weather.json"));
        _clock = new ClockTicker(queue);
        _clock.Tick += () => Updated?.Invoke();
        _timer = queue.CreateTimer();
        _timer.Tick += (_, _) => Sample();

        // Followed all the time, at no cost, so the widget and controls are right when opened.
        Battery = BatteryReader.Read();
        _battery.Changed += () => queue.TryEnqueue(() =>
        {
            Battery = BatteryReader.Read();
            Updated?.Invoke();
        });
        _battery.Start();
    }

    public event Action? Updated;

    public WidgetSettings Settings { get; private set; } = new();

    public BatteryReading? Battery { get; private set; }
    public NetworkSample? Connection { get; private set; }
    public NetworkSpeed? Speed { get; private set; }
    public double? Cpu { get; private set; }
    public MemoryReading? Memory { get; private set; }
    public IReadOnlyList<GpuReading> Gpus { get; private set; } = [];
    public SampleHistory CpuHistory { get; } = new();
    public SampleHistory MemoryHistory { get; } = new();

    public SampleHistory? GpuHistory(long luid) => _gpuHistory.GetValueOrDefault(luid);
    public bool HasSample { get; private set; }
    public bool WarmingUp { get; private set; }

    public WeatherReport? Weather => Settings.Place is { } place ? _weather.Report(place) : null;

    public bool WeatherFailed => _weather.Failed;

    public bool IsStale(WeatherReport report) => _weather.IsStale(report, WeatherInterval);

    private TimeSpan WeatherInterval => TimeSpan.FromMinutes(Settings.WeatherMinutes);

    public Task<IReadOnlyList<Place>?> FindPlaces(string city) => _weather.Search(city);

    public void Apply(WidgetSettings settings)
    {
        Settings = settings;
        RunClock();
        if (_live)
            Sample();
        Updated?.Invoke();
    }

    private void RunClock() => _clock.Run(_live, _live && Settings.Seconds && Wants(WidgetKind.Clock));

    public void SetLive(bool live)
    {
        if (live == _live)
            return;
        _live = live;
        _logger.LogInformation("widgets sampling={Sampling}", live);
        RunClock();
        if (live)
        {
            // Load and speed need two readings, so the second comes quickly.
            WarmingUp = true;
            _timer.Interval = FirstDelay;
            _timer.Start();
            Sample();
            return;
        }

        _timer.Stop();
        HasSample = WarmingUp = false;
        _fetch?.Cancel();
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
        _clock.Run(false, false);
        _fetch?.Cancel();
        _battery.Dispose();
        _network.Dispose();
        _gpu.Dispose();
        _http.Dispose();
    }

    private bool Wants(WidgetKind kind) => Settings.Visible().Any(i => i.Kind == kind);

    private async void Sample()
    {
        if (!_live)
            return;
        FetchWeather();
        if (_sampling)
            return;
        _sampling = true;
        try
        {
            bool wantCpu = Wants(WidgetKind.Cpu), wantMemory = Wants(WidgetKind.Memory);
            bool wantGpu = Wants(WidgetKind.Gpu), wantNetwork = Wants(WidgetKind.Network);
            var (cpu, memory, gpus, connection) = await Task.Run(() =>
            {
                if (!wantGpu)
                    _gpu.Close();
                return (wantCpu ? CpuMemoryReader.ReadCpu() : null,
                    wantMemory ? CpuMemoryReader.ReadMemory() : null,
                    wantGpu ? _gpu.Read() : (IReadOnlyList<GpuReading>)[],
                    wantNetwork ? _network.Read() : null);
            });
            if (!_live)
            {
                _gpu.Close(); // the read may have reopened the counters
                return;
            }

            long now = Environment.TickCount64;
            if (now - _previousAt > 30_000)
            {
                _previousCpu = null; // the PC slept; an average over that means nothing
                CpuHistory.Clear();
                MemoryHistory.Clear();
                _gpuHistory.Clear();
            }
            (Cpu, _previousCpu, _previousAt) = (cpu is null ? null : Metrics.Cpu(_previousCpu, cpu), cpu, now);
            (Memory, Gpus) = (memory, gpus);
            (Speed, _previousNetwork, Connection) = (Network.Speed(_previousNetwork, connection), connection, connection);
            CpuHistory.Add(Cpu);
            MemoryHistory.Add(memory?.Percent);
            if (!wantGpu)
                _gpuHistory.Clear();
            foreach (var gpu in gpus)
            {
                if (!_gpuHistory.TryGetValue(gpu.Luid, out var history))
                    _gpuHistory[gpu.Luid] = history = new();
                history.Add(gpu.Percent);
            }
            if (HasSample || !(wantCpu || wantGpu || wantNetwork))
            {
                WarmingUp = false;
                _timer.Interval = TimeSpan.FromSeconds(Settings.RefreshSeconds);
            }
            HasSample = true;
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

    /// <summary>The service decides whether it is time; most calls ask nothing of the network.</summary>
    private async void FetchWeather()
    {
        if (_fetching || Settings.Place is not { } place || !Wants(WidgetKind.Weather))
            return;
        _fetching = true;
        _fetch?.Dispose();
        _fetch = new();
        try
        {
            var before = (_weather.Report(place), _weather.Failed);
            await _weather.Refresh(place, WeatherInterval, _fetch.Token);
            if (_live && before != (_weather.Report(place), _weather.Failed))
                Updated?.Invoke();
        }
        catch (OperationCanceledException)
        {
            // The island was closed.
        }
        catch (Exception e)
        {
            _logger.LogError(e.GetType().Name + " while reading the weather");
        }
        finally
        {
            _fetching = false;
        }
    }
}
