using Island.Core.Clipboard;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Island.App.Island;

/// <summary>The clipboard tab. Rebuilds its list only while it can be seen.</summary>
public sealed partial class ClipboardView : UserControl
{
    private readonly Dictionary<Guid, BitmapImage> _pictures = [];
    private ClipboardFeature? _feature;
    private string _filter = "All";
    private bool _live, _enabled, _confirming;

    public ClipboardView()
    {
        InitializeComponent();
        All.IsChecked = true;
        _ = new CardRowScroll(List, Back, More);
    }

    public event Action? TurnOnRequested;

    public Control DefaultFocus => Search;

    /// <summary>The box that needs the keyboard when clicked.</summary>
    public TextBox SearchBox => Search;

    internal void Attach(ClipboardFeature feature)
    {
        _feature = feature;
        feature.History.Changed += Show;
        feature.Loaded += Show;
        feature.SaveFailedChanged += () =>
            Problem.Visibility = feature.SaveFailed ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        Show();
    }

    public void SetLive(bool live)
    {
        if (live == _live)
            return;
        _live = live;
        _confirming = false;
        if (live)
            Show();
    }

    private void Show()
    {
        if (!_live || _feature is null)
            return;

        var history = _feature.History;
        var found = history.Find(Search.Text, _filter switch
        {
            "Images" => ClipboardKind.Image,
            "All" => null,
            _ => ClipboardKind.Text,
        }).Where(e => _filter switch
        {
            "Links" => ClipboardRules.IsLink(e.Text),
            "Text" => !ClipboardRules.IsLink(e.Text),
            _ => true,
        }).ToList();
        foreach (var gone in _pictures.Keys.Except(history.Entries.Select(e => e.Id)).ToList())
            _pictures.Remove(gone);
        List.ItemsSource = found.Select(e => new ClipboardRow(e, Picture(e))).ToList();

        Empty.Visibility = found.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        bool none = history.Entries.Count == 0;
        EmptyText.Text = !none ? "No matches."
            : _enabled ? "Nothing copied yet."
            : "Clipboard history is off.\nWhen on, what you copy is kept on this PC, encrypted.";
        TurnOn.Visibility = none && !_enabled ? Visibility.Visible : Visibility.Collapsed;
        ClearAll.IsEnabled = !none;
        ClearAll.Content = _confirming ? "Confirm clear" : "Clear all";
    }

    private BitmapImage? Picture(ClipboardEntry entry)
    {
        if (entry.Png is null)
            return null;
        if (!_pictures.TryGetValue(entry.Id, out var picture))
            _pictures[entry.Id] = picture = ClipboardRow.Picture(entry.Png);
        return picture;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => Show();

    private void OnFilter(object sender, RoutedEventArgs e)
    {
        var chosen = (ToggleButton)sender;
        foreach (var button in new[] { All, Texts, Links, Images })
            button.IsChecked = button == chosen;
        _filter = (string)chosen.Tag;
        Show();
    }

    private async void OnItemClick(object sender, ItemClickEventArgs e) =>
        await _feature!.CopyAsync(((ClipboardRow)e.ClickedItem).Entry);

    private void OnPin(object sender, RoutedEventArgs e)
    {
        var id = (Guid)((Button)sender).Tag;
        var entry = _feature!.History.Entries.FirstOrDefault(x => x.Id == id);
        if (entry is not null)
            _feature.History.Pin(id, !entry.Pinned);
    }

    private void OnDelete(object sender, RoutedEventArgs e) =>
        _feature!.History.Remove((Guid)((Button)sender).Tag);

    // Asked twice in place, because a dialog would not fit the island.
    private void OnClearAll(object sender, RoutedEventArgs e)
    {
        if (_confirming)
        {
            _confirming = false;
            _feature!.Clear();
        }
        else
        {
            _confirming = true;
            Show();
        }
    }

    private void OnTurnOn(object sender, RoutedEventArgs e) => TurnOnRequested?.Invoke();
}
