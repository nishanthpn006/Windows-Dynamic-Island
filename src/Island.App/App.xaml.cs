using Island.App.Island;
using Island.App.Settings;
using Island.Core.Diagnostics;
using Island.Core.Notifications;
using Island.Core.Settings;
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

        string data = DataDirectory(Environment.GetCommandLineArgs());
        var log = new RollingFileLog(Path.Combine(data, "logs"));
        _services = new ServiceCollection()
            .AddLogging(builder => builder.SetMinimumLevel(LogLevel.Information).AddProvider(new FileLoggerProvider(log)))
            .AddSingleton(new SettingsStore(data))
            .AddSingleton(Notifications(Environment.GetCommandLineArgs(), data))
            .AddSingleton<IslandWindow>()
            .BuildServiceProvider();

        var logger = _services.GetRequiredService<ILogger<App>>();
        UnhandledException += (_, e) => logger.LogError(e.Exception, "Unhandled exception");

        _window = _services.GetRequiredService<IslandWindow>();
        var tray = new TrayIcon(() => _window.HiddenByUser);
        tray.SettingsRequested += () => ShowSettings(logger);
        tray.ToggleRequested += _window.ToggleHidden;
        tray.QuitRequested += _window.Close;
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
                _services!.GetRequiredService<INotificationSource>().Access, logger);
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
    /// Windows only announces notifications to apps with package identity, which this one does not have.
    /// </summary>
    private static INotificationSource Notifications(string[] args, string data) =>
        args.Contains("--test-notifications")
            ? new TestNotificationSource(data, DispatcherQueue.GetForCurrentThread())
            : new UnavailableNotificationSource(NotificationAccess.NeedsPackageIdentity);

    /// <summary><c>--data-dir</c> redirects everything the app writes, for tests.</summary>
    private static string DataDirectory(string[] args)
    {
        int index = Array.IndexOf(args, "--data-dir");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsDynamicIsland");
    }
}
