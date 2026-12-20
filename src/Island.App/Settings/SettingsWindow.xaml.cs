using Island.App.Island;
using Island.Core.Display;
using Island.Core.Notifications;
using Island.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Island.App.Settings;

/// <summary>
/// Edits the settings file. Every change is saved at once; the island applies what is saved. The lists
/// (apps left out, pins, shelf) are in SettingsWindow.Lists.cs.
/// </summary>
public sealed partial class SettingsWindow : Window
{
    private static readonly (string Page, string Label, string Glyph)[] Categories =
    [
        ("General", "General", "\uE713"), ("Appearance", "Appearance", "\uE790"),
        ("Behaviour", "Island behaviour", "\uE7C9"), ("Position", "Position and display", "\uE7F4"),
        ("Music", "Music", "\uE8D6"), ("Notifications", "Notifications", "\uEA8F"),
        ("Controls", "Quick controls", "\uE9E9"), ("WidgetsPage", "Widgets", "\uF0E2"),
        ("Clipboard", "Clipboard", "\uE77F"), ("Shelf", "File shelf", "\uE8B7"), ("Websites", "Websites", "\uE774"),
        ("Communication", "Communication", "\uE8BD"), ("Shortcuts", "Shortcuts", "\uE765"),
        ("Audio", "Audio", "\uE7F6"), ("Privacy", "Privacy", "\uE72E"), ("Advanced", "Advanced", "\uE90F"),
    ];

    private readonly SettingsStore _store;
    private readonly IslandWindow _island;
    private readonly ILogger _logger;
    private IReadOnlyList<DisplayInfo> _displays = [];
    private bool _loading;

    public SettingsWindow(SettingsStore store, IslandWindow island, NotificationAccess access,
        IReadOnlyList<string> adapters, ILogger logger)
    {
        (_store, _island, _logger) = (store, island, logger);
        store.Changed += OnSaved;
        Closed += (_, _) => store.Changed -= OnSaved;
        _loading = true; // controls raise change events while they are being built
        InitializeComponent();
        Widgets.Attach(adapters, island.FindPlaces);
        Widgets.Changed += Save;
        NotificationStatus.Text = access switch
        {
            NotificationAccess.Available => "Notifications can be received.",
            NotificationAccess.Denied => "Windows has notification access switched off for this app.",
            NotificationAccess.Unsupported => "Windows could not provide notifications on this PC.",
            _ => "Windows notifications are not connected. To connect them, run "
                + "scripts\\register-identity.ps1 and start the app again.",
        };
        AppWindow.TitleBar.PreferredTheme = Microsoft.UI.Windowing.TitleBarTheme.Dark;
        var primary = island.Displays.FirstOrDefault(d => d.IsPrimary);
        double scale = primary?.Scale ?? 1;
        AppWindow.Resize(new((int)(940 * scale), Math.Min((int)(800 * scale), (int)((primary?.Bounds.Height ?? 1080) * 0.9))));

        foreach (var (page, label, glyph) in Categories)
        {
            var item = new NavigationViewItem { Content = label, Tag = page, Icon = new FontIcon { Glyph = glyph } };
            AutomationProperties.SetAutomationId(item, "Nav_" + page);
            Nav.MenuItems.Add(item);
        }
        Version.Text = "Version " + (typeof(SettingsWindow).Assembly.GetName().Version?.ToString(3) ?? "unknown");

        Show(store.Load(), island.Displays);
        Nav.SelectedItem = Nav.MenuItems[0];
    }

    private sealed record Choice(string Label, string? Id)
    {
        public override string ToString() => Label;
    }

    private void Show(IslandSettings settings, IReadOnlyList<DisplayInfo> displays)
    {
        _loading = true;
        _displays = displays;
        Startup.IsOn = _island.StartsWithWindows;
        Mode.ItemsSource = Enum.GetNames<IslandMode>();
        Mode.SelectedIndex = (int)settings.Mode;
        Theme.ItemsSource = new[] { "Black", "Graphite", "Glass / Transparent" }; // in the enum's order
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
        IslandSize.Value = settings.SizePercent;
        CornerRadius.Value = settings.CornerRadius;
        AnimationSpeed.Value = settings.AnimationSpeedPercent;
        Opacity_.Value = settings.OpacityPercent;
        HoverToOpen.IsOn = settings.HoverToOpen;
        HoverArea.Value = settings.HoverPercent;
        LeaveDelay.Value = settings.LeaveDelayMilliseconds;

        MediaEnabled.IsOn = settings.MediaEnabled;
        MediaAutoExpand.IsOn = settings.MediaAutoExpand;
        MediaShows.ItemsSource = new[] { "While playing or paused", "Only while playing" };
        MediaShows.SelectedIndex = (int)settings.MediaDisplay;
        ShowArtwork.IsOn = settings.ShowArtwork;
        ShowPlaybackControls.IsOn = settings.ShowPlaybackControls;
        ShowProgress.IsOn = settings.ShowProgress;
        LyricsEnabled.IsOn = settings.LyricsEnabled;
        LyricsPreferSynced.IsOn = settings.LyricsPreferSynced;
        LyricsAutoScroll.IsOn = settings.LyricsAutoScroll;
        LyricsSize.ItemsSource = Enum.GetNames<LyricsTextSize>();
        LyricsSize.SelectedIndex = (int)settings.LyricsTextSize;

        NotificationsEnabled.IsOn = settings.NotificationsEnabled;
        NotificationPreviews.IsOn = settings.NotificationPreviews;
        NotificationSeconds.Value = settings.NotificationSeconds;
        NotificationShows.ItemsSource = new[] { "Open the island", "Stay compact" };
        NotificationShows.SelectedIndex = (int)settings.NotificationDisplay;
        CommunicationEnabled.IsOn = settings.CommunicationEnabled;
        MessagingNote.Text = "Communication lists notifications from apps whose name contains: "
            + string.Join(", ", MessagingApps.Names) + ". To leave one app out, add it under Notifications.";

        ShowVolume.IsOn = settings.ShowVolume;
        ShowBrightness.IsOn = settings.ShowBrightness;
        ShowPowerModes.IsOn = settings.ShowPowerModes;
        Widgets.Show(settings.Widgets);
        ClipboardEnabled.IsOn = settings.ClipboardEnabled;
        ClipboardText.IsOn = settings.ClipboardText;
        ClipboardImages.IsOn = settings.ClipboardImages;
        ClipboardExcludeSensitive.IsOn = settings.ClipboardExcludeSensitive;
        ClipboardLimit.Value = settings.ClipboardLimit;
        ShelfPersist.IsOn = settings.ShelfPersist;
        ShelfThumbnails.IsOn = settings.ShelfThumbnails;
        MaxSites.Value = settings.MaxPinnedSites;
        Hotkey.ItemsSource = Enumerable.Range('A', 26).Select(c => ((char)c).ToString()).ToList();
        Hotkey.SelectedItem = settings.HotkeyLetter;
        ShowLists(settings);
        _loading = false;
    }

    private void OnChanged(object sender, RoutedEventArgs e) => Save();

    private void OnSlid(object sender, RangeBaseValueChangedEventArgs e) => Save();

    private void OnNumberChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => Save();

    private void OnCategory(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem { Tag: string page } item)
            Open(page, (string)item.Content);
    }

    private void Open(string page, string title)
    {
        Heading.Text = title;
        foreach (var other in Pages.Children.OfType<StackPanel>())
            other.Visibility = other.Name == page ? Visibility.Visible : Visibility.Collapsed;
        Scroller.ChangeView(null, 0, null, true);
        if (page is "Shelf" or "Websites" or "Shortcuts") // the island can change these too
            ShowLists(_store.Load());
        if (page == "Audio")
            ShowDevices();
    }

    /// <summary>A setting the search can find.</summary>
    private sealed record Found(string Label, string Page, Control? Control)
    {
        public override string ToString() => Label;
    }

    private IEnumerable<Found> Search_(string text) => Categories.SelectMany(category =>
            Named((UIElement)Pages.FindName(category.Page))
                .Select(found => new Found($"{found.Label}  ·  {category.Label}", category.Page, found.Control))
                .Prepend(new Found(category.Label, category.Page, null)))
        .Where(f => f.Label.Contains(text, StringComparison.OrdinalIgnoreCase))
        .Take(8);

    private static IEnumerable<(string Label, Control? Control)> Named(UIElement element)
    {
        string? label = element switch
        {
            ToggleSwitch t => t.Header as string,
            ComboBox c => c.Header as string,
            Slider s => s.Header as string,
            NumberBox n => n.Header as string,
            Button b => b.Content as string,
            TextBox t => t.PlaceholderText,
            _ => null,
        };
        if (label is not null)
            return [(label, (Control)element)];
        return element switch
        {
            Panel panel => panel.Children.SelectMany(Named),
            UserControl { Content: UIElement content } => Named(content),
            TextBlock { Text.Length: > 0 and < 50 } heading => [(heading.Text, null)],
            _ => [],
        };
    }

    private void OnSearchTyped(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
            sender.ItemsSource = sender.Text.Trim().Length == 0 ? null : Search_(sender.Text.Trim()).ToList();
    }

    private void OnSearchChosen(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var found = args.ChosenSuggestion as Found ?? Search_(args.QueryText.Trim()).FirstOrDefault();
        if (found is null || args.QueryText.Trim().Length == 0)
            return;
        Nav.SelectedItem = Nav.MenuItems.OfType<NavigationViewItem>().First(i => (string)i.Tag == found.Page);
        if (found.Control is { } control)
        {
            Scroller.UpdateLayout();
            control.StartBringIntoView();
            control.Focus(FocusState.Keyboard);
        }
    }

    private async void OnStartup(object sender, RoutedEventArgs e)
    {
        if (_loading || _island.SetStartsWithWindows(Startup.IsOn))
            return;
        _loading = true;
        Startup.IsOn = _island.StartsWithWindows;
        _loading = false;
        await Tell("Windows did not accept the change.");
    }

    /// <summary>The island can turn clipboard history on; show it.</summary>
    private void OnSaved(IslandSettings settings)
    {
        bool loading = _loading;
        _loading = true;
        ClipboardEnabled.IsOn = settings.ClipboardEnabled;
        _loading = loading;
    }

    private async void OnRestoreDefaults(object sender, RoutedEventArgs e)
    {
        if (!await Confirm("Restore default settings?", "Your choices on every page are replaced. Stored data stays.",
                "Restore"))
            return;
        Show(new IslandSettings(), _displays);
        Change(_ => new IslandSettings());
    }

    /// <summary>Asked before anything that cannot be undone.</summary>
    private async Task<bool> Confirm(string title, string body, string action)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            RequestedTheme = ElementTheme.Dark,
            Title = title,
            Content = body,
            PrimaryButtonText = action,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async Task Tell(string message) => await new ContentDialog
    {
        XamlRoot = Root.XamlRoot,
        RequestedTheme = ElementTheme.Dark,
        Content = message,
        CloseButtonText = "OK",
    }.ShowAsync();

    /// <summary>Takes what the controls now say into the saved settings.</summary>
    private void Save()
    {
        if (_loading)
            return;

        // An emptied number box reads as NaN.
        static int Number(NumberBox box, int empty = 0) => double.IsNaN(box.Value) ? empty : (int)Math.Round(box.Value);
        static int Level(Slider slider) => (int)Math.Round(slider.Value);

        // From what is saved, so that a setting without a control here is never lost.
        Change(s => s with
        {
            Mode = (IslandMode)Mode.SelectedIndex,
            Theme = (IslandTheme)Theme.SelectedIndex,
            HorizontalOffset = Number(HorizontalOffset),
            VerticalOffset = Number(VerticalOffset),
            MonitorId = (Monitor.SelectedItem as Choice)?.Id,
            HideInFullscreen = HideInFullscreen.IsOn,
            ReduceMotion = ReduceMotion.IsOn,
            SizePercent = Level(IslandSize),
            CornerRadius = Level(CornerRadius),
            AnimationSpeedPercent = Level(AnimationSpeed),
            OpacityPercent = Level(Opacity_),
            HoverToOpen = HoverToOpen.IsOn,
            HoverPercent = Level(HoverArea),
            LeaveDelayMilliseconds = Level(LeaveDelay),
            MediaEnabled = MediaEnabled.IsOn,
            MediaAutoExpand = MediaAutoExpand.IsOn,
            MediaDisplay = (MediaDisplay)MediaShows.SelectedIndex,
            ShowArtwork = ShowArtwork.IsOn,
            ShowPlaybackControls = ShowPlaybackControls.IsOn,
            ShowProgress = ShowProgress.IsOn,
            LyricsEnabled = LyricsEnabled.IsOn,
            LyricsPreferSynced = LyricsPreferSynced.IsOn,
            LyricsAutoScroll = LyricsAutoScroll.IsOn,
            LyricsTextSize = (LyricsTextSize)LyricsSize.SelectedIndex,
            NotificationsEnabled = NotificationsEnabled.IsOn,
            NotificationSeconds = Number(NotificationSeconds, 5),
            NotificationPreviews = NotificationPreviews.IsOn,
            NotificationDisplay = (NotificationDisplay)NotificationShows.SelectedIndex,
            CommunicationEnabled = CommunicationEnabled.IsOn,
            ShowVolume = ShowVolume.IsOn,
            ShowBrightness = ShowBrightness.IsOn,
            ShowPowerModes = ShowPowerModes.IsOn,
            ClipboardEnabled = ClipboardEnabled.IsOn,
            ClipboardText = ClipboardText.IsOn,
            ClipboardImages = ClipboardImages.IsOn,
            ClipboardLimit = Number(ClipboardLimit, 50),
            ClipboardExcludeSensitive = ClipboardExcludeSensitive.IsOn,
            ShelfPersist = ShelfPersist.IsOn,
            ShelfThumbnails = ShelfThumbnails.IsOn,
            MaxPinnedSites = Level(MaxSites),
            HotkeyLetter = Hotkey.SelectedItem as string ?? "I",
            Widgets = Widgets.Value,
        });
    }

    private void Change(Func<IslandSettings, IslandSettings> change)
    {
        try
        {
            _store.Save(change(_store.Load()));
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
