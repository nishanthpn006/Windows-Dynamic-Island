using Island.App.Island;
using Island.Core.Diagnostics;
using Island.Core.Settings;
using Island.Platform.Windows.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;

namespace Island.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private ServiceProvider? _services;
    private IslandWindow? _window;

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
            .AddSingleton<IslandWindow>()
            .BuildServiceProvider();

        var logger = _services.GetRequiredService<ILogger<App>>();
        UnhandledException += (_, e) => logger.LogError(e.Exception, "Unhandled exception");

        _window = _services.GetRequiredService<IslandWindow>();
        _window.Closed += (_, _) =>
        {
            logger.LogInformation("closing");
            _services.Dispose();
            _instance.Dispose();
        };
        _window.ShowIsland();
    }

    /// <summary><c>--data-dir</c> redirects everything the app writes, for tests.</summary>
    private static string DataDirectory(string[] args)
    {
        int index = Array.IndexOf(args, "--data-dir");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsDynamicIsland");
    }
}
