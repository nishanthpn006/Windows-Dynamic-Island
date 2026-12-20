using Island.Platform.Windows.Widgets;
using Island.App.Island;
using Island.App.Settings;
using Island.Core.Diagnostics;
using Island.Core.Notifications;
using Island.Core.Settings;
using Island.Platform.Windows.Notifications;
using Island.Platform.Windows.Tray;
using Island.Platform.Windows.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Island.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private ServiceProvider? _services;
    private IslandWindow? _window;
    private SettingsWindow? _settingsWindow;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _instance = SingleInstance.TryAcquire("WindowsDynamicIsland");
        if (_instance is null)
        {
            Exit();
            return;
        }

        string data = FindDataDirectory(Environment.GetCommandLineArgs());
        var log = new RollingFileLog(Path.Combine(data, "logs"));
        _services = new ServiceCollection()
            .AddLogging(builder => builder.SetMinimumLevel(LogLevel.Information).AddProvider(new FileLoggerProvider(log)))
            .AddSingleton(new SettingsStore(data))
            .AddSingleton(new DataDirectory(data))
            .AddSingleton(services => Notifications(
                Environment.GetCommandLineArgs(), data, services.GetRequiredService<ILogger<App>>()))
            .AddSingleton<IslandWindow>()
            .BuildServiceProvider();

        var logger = _services.GetRequiredService<ILogger<App>>();
        UnhandledException += (_, e) => logger.LogError(e.Exception, "Unhandled exception");

        _window = _services.GetRequiredService<IslandWindow>();
        var tray = new TrayIcon(() => _window.HiddenByUser, () => _window.IsRecording);
        tray.StopRecordingRequested += _window.StopRecording;
        tray.SettingsRequested += () => ShowSettings(logger);
        _window.SettingsRequested += () => ShowSettings(logger);
        tray.ToggleRequested += _window.ToggleHidden;
        tray.QuitRequested += _window.Quit;
        tray.Placed += added => logger.LogInformation("tray icon added={Added}", added);

        _window.Closed += (_, _) =>
        {
            logger.LogInformation("closing");
            tray.Dispose();
            _settingsWindow?.Close(); // the app ends with its last window
            _services.Dispose();
            _instance.Dispose();
        };
        _window.ShowIsland();
        tray.Show();
    }

    /// <summary>At most one settings window; closing it leaves the island running.</summary>
    private void ShowSettings(ILogger logger)
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(
                _services!.GetRequiredService<SettingsStore>(), _window!.Displays,
                _services!.GetRequiredService<INotificationSource>().Access, _window.ClearClipboard, _window.ClearShelf,
                GpuReader.AdapterNames(), _window.FindPlaces, logger);
            _settingsWindow.Closed += (_, _) =>
            {
                _settingsWindow = null;
                logger.LogInformation("settings closed");
            };
            logger.LogInformation("settings opened");
        }
        _settingsWindow.Activate();
    }

    /// <summary>
    /// Windows only announces notifications to apps with package identity; see scripts/register-identity.ps1.
    /// </summary>
    private static INotificationSource Notifications(string[] args, string data, ILogger logger) =>
        args.Contains("--test-notifications")
            ? new TestNotificationSource(data, DispatcherQueue.GetForCurrentThread())
            : WindowsNotificationSource.HasIdentity
                ? new WindowsNotificationSource(DispatcherQueue.GetForCurrentThread(), logger)
                : new UnavailableNotificationSource(NotificationAccess.NeedsPackageIdentity);

    /// <summary><c>--data-dir</c> redirects everything the app writes, for tests.</summary>
    private static string FindDataDirectory(string[] args)
    {
        int index = Array.IndexOf(args, "--data-dir");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsDynamicIsland");
    }
}
