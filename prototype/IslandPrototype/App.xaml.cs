using Microsoft.UI.Xaml;

namespace IslandPrototype;

public partial class App : Application
{
    private IslandWindow? _window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new IslandWindow(Options.Parse(Environment.GetCommandLineArgs()));
        _window.ShowIsland();
    }
}

/// <summary>Diagnostic switches used to verify the prototype.</summary>
public sealed record Options(bool SelfTest, bool NoRegion, string? LogPath)
{
    public static Options Parse(string[] args)
    {
        int log = Array.IndexOf(args, "--log");
        return new Options(
            args.Contains("--selftest"),
            args.Contains("--noregion"),
            log >= 0 && log + 1 < args.Length ? args[log + 1] : null);
    }
}
