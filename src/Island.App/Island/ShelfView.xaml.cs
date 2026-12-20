using Island.Core.Shelf;
using Island.Platform.Windows.Shelf;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Island.App.Island;

/// <summary>The Files tab. Files are looked at only while it can be seen; nothing watches them.</summary>
public sealed partial class ShelfView : UserControl
{
    private ShelfFeature? _feature;
    private bool _live, _confirming;
    private int _version;

    public ShelfView()
    {
        InitializeComponent();
        _ = new CardRowScroll(List, Back, More);
    }

    /// <summary>The window owns the picker, so it opens it.</summary>
    public event Action? AddRequested;

    public Control DefaultFocus => AddFiles;

    internal void Attach(ShelfFeature feature)
    {
        _feature = feature;
        feature.Shelf.Changed += Show;
        feature.SettingsChanged += Show;
    }

    public void SetLive(bool live)
    {
        if (live == _live)
            return;
        _live = live;
        _confirming = false;
        Status.Text = "";
        if (live)
            Show();
    }

    private async void Show()
    {
        int version = ++_version;
        if (!_live || _feature is null)
            return;

        var paths = _feature.Shelf.Items.Select(i => i.Path).ToList();
        Empty.Visibility = paths.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearShelf.IsEnabled = paths.Count > 0;
        ClearShelf.Content = _confirming ? "Confirm clear" : "Clear";
        if (_feature.SaveFailed)
            Status.Text = "The shelf could not be saved.";
        List.ItemsSource = paths.Select(p => new ShelfRow(p, null, null, null)).ToList();

        bool pictures = _feature.Thumbnails;
        var rows = await Task.WhenAll(paths.Select(p => Row(p, pictures)));
        if (version == _version) // a later change has its own pass
            List.ItemsSource = rows.ToList();
    }

    private static async Task<ShelfRow> Row(string path, bool pictures)
    {
        var info = await ShelfFiles.InspectAsync(path);
        if (info.Status != ShelfStatus.Available)
            return new(path, info, null, null);

        var (type, bytes) = await WindowsShelfFiles.DescribeAsync(path, pictures);
        return new(path, info, type, bytes is null ? null : Picture(bytes));
    }

    private static BitmapImage Picture(byte[] bytes) => ClipboardRow.Picture(bytes);

    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        var row = (ShelfRow)e.ClickedItem;
        if (row.Available && WindowsShelfFiles.Open(row.Path))
            Status.Text = "";
        else
        {
            Status.Text = "That file could not be opened.";
            Show();
        }
    }

    private void OnRemove(object sender, RoutedEventArgs e) => _feature!.Shelf.Remove((string)((Button)sender).Tag);

    private void OnAdd(object sender, RoutedEventArgs e) => AddRequested?.Invoke();

    private void OnClear(object sender, RoutedEventArgs e)
    {
        if (_confirming)
        {
            _confirming = false;
            _feature!.Shelf.Clear();
        }
        else
        {
            _confirming = true;
            Show();
        }
    }
}
