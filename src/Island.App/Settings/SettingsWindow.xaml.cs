using Island.Core.Weather;
using Island.Core.Controls;
using Island.Core.Display;
using Island.Core.Notifications;
using Island.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Island.App.Settings;

/// <summary>Edits the settings file. Every change is saved at once; the island applies what is saved.</summary>
public sealed partial class SettingsWindow : Window
{
    private readonly SettingsStore _store;
    private readonly ILogger _logger;
    private readonly Action _clearClipboard;
    private readonly Action _clearShelf;
    private bool _loading;

    public SettingsWindow(SettingsStore store, IReadOnlyList<DisplayInfo> displays, NotificationAccess access,
        Action clearClipboard, Action clearShelf, IReadOnlyList<string> adapters,
        Func<string, Task<IReadOnlyList<Place>?>> findPlaces, ILogger logger)
    {
        _store = store;
        _clearClipboard = clearClipboard;
        _clearShelf = clearShelf;
        store.Changed += OnSaved;
        Closed += (_, _) => store.Changed -= OnSaved;
        _logger = logger;
        InitializeComponent();
        Widgets.Attach(adapters, findPlaces);
        Widgets.Changed += Save;
        NotificationStatus.Text = access switch
        {
            NotificationAccess.Available => "Notifications can be received.",
            NotificationAccess.Denied => "Windows has notification access switched off for this app.",
            NotificationAccess.Unsupported => "Windows could not provide notifications on this PC.",
            _ => "Windows notifications are not connected. To connect them, run "
                + "scripts\\register-identity.ps1 and start the app again.",
        };
        AppWindow.TitleBar.PreferredTheme = Microsoft.UI.Windowing.TitleBarTheme.UseDefaultAppMode;

        double scale = displays.FirstOrDefault(d => d.IsPrimary)?.Scale ?? 1;
        AppWindow.Resize(new((int)(440 * scale), (int)(720 * scale)));

        Show(store.Load(), displays);
    }

    private IReadOnlyList<DisplayInfo> _displays = [];

    private sealed record Choice(string Label, string? Id)
    {
        public override string ToString() => Label;
    }

    private void Show(IslandSettings settings, IReadOnlyList<DisplayInfo> displays)
    {
        _loading = true;
        _displays = displays;
        Mode.ItemsSource = Enum.GetNames<IslandMode>();
        Mode.SelectedIndex = (int)settings.Mode;
        Theme.ItemsSource = Enum.GetNames<IslandTheme>();
        Theme.SelectedIndex = (int)settings.Theme;

        List<Choice> monitors = [new("Primary monitor", null)];
        monitors.AddRange(displays.Select((d, i) =>
            new Choice($"Monitor {i + 1} ({d.Bounds.Width} x {d.Bounds.Height})", d.Id)));
        // Keep an unplugged choice selectable, so opening this window does not forget it.
        if (settings.MonitorId is { } saved && monitors.All(m => m.Id != saved))
            monitors.Add(new("Saved monitor (not connected)", saved));
        Monitor.ItemsSource = monitors;
        Monitor.SelectedIndex = monitors.FindIndex(m => m.Id == settings.MonitorId);

        HorizontalOffset.Value = settings.HorizontalOffset;
        VerticalOffset.Value = settings.VerticalOffset;
        HideInFullscreen.IsOn = settings.HideInFullscreen;
        ReduceMotion.IsOn = settings.ReduceMotion;
        MediaEnabled.IsOn = settings.MediaEnabled;
        MediaAutoExpand.IsOn = settings.MediaAutoExpand;
        MediaShows.ItemsSource = new[] { "While playing or paused", "Only while playing" };
        MediaShows.SelectedIndex = (int)settings.MediaDisplay;
        NotificationsEnabled.IsOn = settings.NotificationsEnabled;
        NotificationPreviews.IsOn = settings.NotificationPreviews;
        NotificationSeconds.Value = settings.NotificationSeconds;
        NotificationShows.ItemsSource = new[] { "Open the island", "Stay compact" };
        NotificationShows.SelectedIndex = (int)settings.NotificationDisplay;
        ClipboardEnabled.IsOn = settings.ClipboardEnabled;
        ClipboardText.IsOn = settings.ClipboardText;
        ClipboardImages.IsOn = settings.ClipboardImages;
        ClipboardExcludeSensitive.IsOn = settings.ClipboardExcludeSensitive;
        ClipboardLimit.Value = settings.ClipboardLimit;
        ShelfPersist.IsOn = settings.ShelfPersist;
        ShelfThumbnails.IsOn = settings.ShelfThumbnails;
        ShowVolume.IsOn = settings.ShowVolume;
        ShowBrightness.IsOn = settings.ShowBrightness;
        Widgets.Show(settings.Widgets);
        ShortcutChoices.Children.Clear();
        foreach (var shortcut in Shortcuts.All)
        {
            var box = new CheckBox
            {
                Content = shortcut.Label,
                Tag = shortcut.Id,
                IsChecked = settings.HiddenShortcuts?.Contains(shortcut.Id) != true,
            };
            box.Checked += OnChanged;
            box.Unchecked += OnChanged;
            ShortcutChoices.Children.Add(box);
        }
        _loading = false;
    }

    private void OnChanged(object sender, RoutedEventArgs e) => Save();

    private void OnNumberChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => Save();

    private void OnClearClipboard(object sender, RoutedEventArgs e)
    {
        if ((string)ClearClipboard.Content == "Erase clipboard history")
        {
            ClearClipboard.Content = "Confirm: erase everything";
            return;
        }
        _clearClipboard();
        ClearClipboard.Content = "Erase clipboard history";
    }

    private void OnClearShelf(object sender, RoutedEventArgs e) => _clearShelf();

    /// <summary>The island can turn clipboard history on; without this the next save here would undo it.</summary>
    private void OnSaved(IslandSettings settings)
    {
        bool loading = _loading;
        _loading = true;
        ClipboardEnabled.IsOn = settings.ClipboardEnabled;
        _loading = loading;
    }

    private void OnRestoreDefaults(object sender, RoutedEventArgs e)
    {
        Show(new IslandSettings(), _displays);
        Save();
    }

    private void Save()
    {
        if (_loading)
            return;

        // An emptied number box reads as NaN.
        static int Number(NumberBox box, int empty = 0) => double.IsNaN(box.Value) ? empty : (int)Math.Round(box.Value);

        try
        {
            _store.Save(new IslandSettings(
                Mode: (IslandMode)Mode.SelectedIndex,
                Theme: (IslandTheme)Theme.SelectedIndex,
                HorizontalOffset: Number(HorizontalOffset),
                VerticalOffset: Number(VerticalOffset),
                MonitorId: (Monitor.SelectedItem as Choice)?.Id,
                HideInFullscreen: HideInFullscreen.IsOn,
                ReduceMotion: ReduceMotion.IsOn,
                MediaEnabled: MediaEnabled.IsOn,
                MediaAutoExpand: MediaAutoExpand.IsOn,
                MediaDisplay: (MediaDisplay)MediaShows.SelectedIndex,
                NotificationsEnabled: NotificationsEnabled.IsOn,
                NotificationSeconds: Number(NotificationSeconds, 5),
                NotificationPreviews: NotificationPreviews.IsOn,
                NotificationDisplay: (NotificationDisplay)NotificationShows.SelectedIndex,
                ClipboardEnabled: ClipboardEnabled.IsOn,
                ClipboardText: ClipboardText.IsOn,
                ClipboardImages: ClipboardImages.IsOn,
                ClipboardLimit: Number(ClipboardLimit, 50),
                ClipboardExcludeSensitive: ClipboardExcludeSensitive.IsOn,
                ShelfPersist: ShelfPersist.IsOn,
                ShelfThumbnails: ShelfThumbnails.IsOn,
                ShowVolume: ShowVolume.IsOn,
                ShowBrightness: ShowBrightness.IsOn,
                HiddenShortcuts: [.. ShortcutChoices.Children.OfType<CheckBox>()
                    .Where(b => b.IsChecked != true).Select(b => (string)b.Tag)])
            { Widgets = Widgets.Value });
            Error.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Settings could not be saved");
            Error.Text = "Settings could not be saved: " + ex.Message;
            Error.Visibility = Visibility.Visible;
        }
    }
}
