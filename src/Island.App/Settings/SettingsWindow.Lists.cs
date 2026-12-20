using Actions = Island.Core.Controls.Shortcuts;
using Island.Core.Settings;
using Island.Platform.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Island.App.Settings;

/// <summary>The parts of Settings that are lists, and the actions that erase things.</summary>
public sealed partial class SettingsWindow
{
    private void ShowLists(IslandSettings settings)
    {
        ShowExclusions(NotificationExclusions, "App name, as its notifications show it", settings.NotificationExcludedApps,
            list => Change(s => s with { NotificationExcludedApps = list }), "NotificationApp");
        ShowExclusions(ClipboardExclusions, "Program name, for example KeePass", settings.ClipboardExcludedApps,
            list => Change(s => s with { ClipboardExcludedApps = list }), "ClipboardApp");
        ShowControls(settings);

        Fill(ShelfList, "The shelf is empty.", _island.ShelfItems.Select(item =>
            Row(Path.GetFileName(item.Path), item.Path, "Remove", () => _island.RemoveFromShelf(item.Path))));
        Fill(SiteList, "No websites pinned.", _island.PinnedSites.Select(site =>
            Row(site.Title, site.Url, "Remove", () => _island.RemoveSite(site.Url))));
        Fill(AppList, "No programs added.", _island.PinnedApps.Select(app =>
            Row(app.Name, app.Path, "Remove", () => _island.RemoveApp(app.Path))));
    }

    private static void Fill(StackPanel list, string empty, IEnumerable<FrameworkElement> rows)
    {
        list.Children.Clear();
        foreach (var row in rows)
            list.Children.Add(row);
        if (list.Children.Count == 0)
            list.Children.Add(new TextBlock { Text = empty, Opacity = 0.6 });
    }

    /// <summary>A name, where it points, and one thing to do with it.</summary>
    private Grid Row(string name, string detail, string action, Action done)
    {
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(new TextBlock
        {
            Text = detail, FontSize = 11, Opacity = 0.6, TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var button = new Button { Content = action };
        AutomationProperties.SetName(button, $"{action} {name}");
        button.Click += (_, _) =>
        {
            done();
            ShowLists(_store.Load());
        };
        Grid.SetColumn(button, 1);
        row.Children.Add(text);
        row.Children.Add(button);
        return row;
    }

    private void ShowExclusions(StackPanel panel, string hint, IReadOnlyList<string>? names,
        Action<IReadOnlyList<string>> save, string id)
    {
        panel.Children.Clear();
        List<string> list = [.. names ?? []];
        foreach (string name in list)
            panel.Children.Add(Row(name, "Left out", "Remove", () => save([.. list.Where(n => n != name)])));

        var box = new TextBox { PlaceholderText = hint, Width = 320, MaxLength = 100 };
        AutomationProperties.SetAutomationId(box, id + "Name");
        var add = new Button { Content = "Leave out" };
        AutomationProperties.SetAutomationId(add, id + "Add");
        add.Click += (_, _) =>
        {
            string name = box.Text.Trim();
            if (name.Length == 0 || list.Contains(name, StringComparer.OrdinalIgnoreCase))
                return;
            save([.. list, name]);
            ShowLists(_store.Load());
        };
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        line.Children.Add(box);
        line.Children.Add(add);
        panel.Children.Add(line);
    }

    private static string TileName(string id) => id switch
    {
        "mute" => "Mute",
        "battery" => "Battery",
        _ => Actions.All.First(s => s.Id == id).Label,
    };

    /// <summary>Every button, in order, with a box to show it and arrows to move it.</summary>
    private void ShowControls(IslandSettings settings)
    {
        ControlList.Children.Clear();
        List<string> order = [.. Actions.Arrange(settings.ControlOrder, null)];
        for (int i = 0; i < order.Count; i++)
        {
            string id = order[i];
            int at = i;
            var show = new CheckBox
            {
                Content = TileName(id),
                IsChecked = settings.HiddenShortcuts?.Contains(id) != true,
                MinWidth = 220,
            };
            AutomationProperties.SetAutomationId(show, "Show_" + id);
            show.Click += (_, _) => Change(s => s with
            {
                HiddenShortcuts = show.IsChecked == true
                    ? [.. (s.HiddenShortcuts ?? []).Where(h => h != id)]
                    : [.. (s.HiddenShortcuts ?? []).Append(id).Distinct()],
            });

            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            row.Children.Add(show);
            row.Children.Add(Mover("\uE70E", "up", at - 1));
            row.Children.Add(Mover("\uE70D", "down", at + 1));
            ControlList.Children.Add(row);

            Button Mover(string glyph, string way, int to)
            {
                var button = new Button
                {
                    Content = new FontIcon { Glyph = glyph, FontSize = 12 },
                    IsEnabled = to >= 0 && to < order.Count,
                };
                AutomationProperties.SetName(button, $"Move {TileName(id)} {way}");
                button.Click += (_, _) =>
                {
                    List<string> moved = [.. order];
                    moved.RemoveAt(at);
                    moved.Insert(to, id);
                    Change(s => s with { ControlOrder = moved });
                    ShowControls(_store.Load());
                };
                return button;
            }
        }
    }

    private void ShowDevices()
    {
        _loading = true;
        foreach (var (box, microphone) in new[] { (Output, false), (Input, true) })
        {
            var devices = _island.AudioDevices(microphone);
            box.ItemsSource = devices.Select(d => new Choice(d.Name, d.Id)).ToList();
            box.SelectedIndex = devices.ToList().FindIndex(d => d.InUse);
            box.IsEnabled = devices.Count > 0;
            box.PlaceholderText = devices.Count > 0 ? "" : "None connected";
        }
        _loading = false;
    }

    private async void OnDevice(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || sender is not ComboBox { SelectedItem: Choice { Id: { } id } } box)
            return;
        if (!_island.UseAudioDevice(box == Input, id))
        {
            await Tell("Windows did not switch to that device.");
            ShowDevices();
        }
    }

    private void OnAddSite(object sender, RoutedEventArgs e)
    {
        if (_island.AddSite(SiteAddress.Text))
            SiteAddress.Text = "";
        else
            _ = Tell("Not added: it must be a new web address, and there must be room for it.");
        ShowLists(_store.Load());
    }

    private async void OnAddApp(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(AppWindow.Id);
        picker.FileTypeFilter.Add(".exe");
        picker.FileTypeFilter.Add(".lnk");
        if (await picker.PickSingleFileAsync() is not { } chosen)
            return;
        if (!_island.AddApp(chosen.Path))
            await Tell("Not added. It is already there, or every slot is taken.");
        ShowLists(_store.Load());
    }

    private async void OnClearClipboard(object sender, RoutedEventArgs e)
    {
        if (await Confirm("Erase clipboard history?", "Every entry is removed, pinned ones too.", "Erase"))
            _island.ClearClipboard();
    }

    private async void OnClearShelf(object sender, RoutedEventArgs e)
    {
        if (!await Confirm("Clear the shelf?", "The list is emptied. The files themselves are not touched.", "Clear"))
            return;
        _island.ClearShelf();
        ShowLists(_store.Load());
    }

    private async void OnClearLyrics(object sender, RoutedEventArgs e)
    {
        if (await Confirm("Clear cached lyrics?", "They are looked up again when next wanted.", "Clear"))
            _island.ClearLyrics();
    }

    private void OnClearNotifications(object sender, RoutedEventArgs e) => _island.ClearNotifications();

    private async void OnClearCache(object sender, RoutedEventArgs e)
    {
        if (await Confirm("Clear cached data?", "Lyrics, website icons and weather are fetched again when wanted.",
                "Clear"))
            _island.ClearCaches();
    }

    private void OnOpenData(object sender, RoutedEventArgs e) => _island.OpenDataFolder(logs: false);

    private void OnOpenLogs(object sender, RoutedEventArgs e) => _island.OpenDataFolder(logs: true);

    private async void OnReset(object sender, RoutedEventArgs e)
    {
        if (!await Confirm("Reset everything?",
                "Settings return to their defaults and clipboard history, the shelf, pins and caches are erased. "
                + "This cannot be undone. Your files are not touched.", "Reset everything"))
            return;
        _island.ClearClipboard();
        _island.ClearShelf();
        _island.ClearPins();
        _island.ClearCaches();
        _island.SetStartsWithWindows(false);
        Change(_ => new IslandSettings());
        Show(new IslandSettings(), _displays);
    }
}
