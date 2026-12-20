using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Island.Core.Links;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace Island.App.Island;

/// <summary>Screenshot, snip and record, and slots for programs the user chose.</summary>
public sealed partial class ShortcutsView : UserControl
{
    private Pins? _pins;
    private bool _live;

    public ShortcutsView() => InitializeComponent();

    /// <summary>The window owns the picker, so it opens it.</summary>
    public event Action? AddRequested;

    public event Action? ScreenshotRequested;

    /// <summary>Start if nothing is recording, else stop.</summary>
    public event Action? RecordRequested;

    public Control DefaultFocus => Snip;

    /// <summary>The line under the slots, for what happened to a screenshot or recording.</summary>
    internal void Say(string text) => Status.Text = text;

    /// <summary>Null when not recording.</summary>
    internal void ShowRecording(string? elapsed)
    {
        bool on = elapsed is not null;
        RecordIcon.Glyph = on ? "\uE71A" : "\uEA3B";
        RecordText.Text = on ? "Stop  " + elapsed : "Record";
        AutomationProperties.SetName(Record, on ? "Stop recording" : "Start recording");
    }

    internal void DisableRecording(string why)
    {
        Record.IsEnabled = false;
        ToolTipService.SetToolTip(Record, why);
    }

    internal void Attach(Pins pins) => _pins = pins;

    public void SetLive(bool live)
    {
        if (live == _live)
            return;
        _live = live;
        if (live)
            Show();
    }

    internal void Add(string path)
    {
        if (_pins is null)
            return;
        bool added = _pins.AddApp(path);
        Status.Text = !added ? "Not added. Choose a program or shortcut that is not already there."
            : _pins.SaveFailed ? "The slot could not be saved." : "";
        Show();
    }

    /// <summary>The pins were changed somewhere else.</summary>
    public void Reload() => Show();

    private void Show()
    {
        Slots.Children.Clear();
        if (_pins is null)
            return;
        for (int n = 0; n < Pins.MaxApps; n++)
        {
            var slot = n < _pins.Apps.Count ? Filled(_pins.Apps[n]) : Empty(n + 1);
            Grid.SetColumn(slot, n);
            Slots.Children.Add(slot);
        }
    }

    private static Button Slot(FrameworkElement icon, string label, string name)
    {
        var holder = new Grid { Height = 28 };
        holder.Children.Add(icon);
        var content = new StackPanel { Spacing = 6 };
        content.Children.Add(holder);
        content.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        });
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["ChipButton"],
            Padding = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            CornerRadius = new CornerRadius(14),
            Content = content,
        };
        AutomationProperties.SetName(button, name);
        return button;
    }

    private FrameworkElement Empty(int number)
    {
        var button = Slot(new FontIcon { Glyph = "\uE710", FontSize = 14, Opacity = 0.6 }, "Add", $"Add an app to slot {number}");
        button.Click += (_, _) => AddRequested?.Invoke();
        return button;
    }

    private Grid Filled(AppSlot app)
    {
        var image = new Image { Width = 28, Height = 28, Stretch = Stretch.Uniform };
        Picture(image, app.Path);
        var open = Slot(image, app.Name, "Start " + app.Name);
        ToolTipService.SetToolTip(open, app.Path);
        open.Click += (_, _) => Start(app.Path, app.Name);

        var remove = new Button
        {
            Style = (Style)Application.Current.Resources["IconButton"],
            Width = 18,
            Height = 18,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Content = new FontIcon { Glyph = "\uE711", FontSize = 8, Opacity = 0.6 },
        };
        AutomationProperties.SetName(remove, "Remove " + app.Name);
        remove.Click += (_, _) =>
        {
            _pins!.RemoveApp(app.Path);
            Show();
        };
        var slot = new Grid();
        slot.Children.Add(open);
        slot.Children.Add(remove);
        return slot;
    }

    /// <summary>The program's own icon. A file that is gone keeps its name and no picture.</summary>
    private static async void Picture(Image image, string path)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, 48);
            if (thumbnail is null)
                return;
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(thumbnail);
            image.Source = bitmap;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or COMException)
        {
        }
    }

    private void Start(string target, string label)
    {
        try
        {
            var start = new ProcessStartInfo(target) { UseShellExecute = true };
            if (Path.GetDirectoryName(target) is { Length: > 0 } folder)
                start.WorkingDirectory = folder;
            Process.Start(start)?.Dispose();
            Status.Text = "";
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            Status.Text = $"Windows could not start {label}.";
        }
    }

    private void OnShot(object sender, RoutedEventArgs e) => ScreenshotRequested?.Invoke();

    private void OnRecord(object sender, RoutedEventArgs e) => RecordRequested?.Invoke();

    private void OnSnip(object sender, RoutedEventArgs e) => Start("ms-screenclip:", "the snipping overlay");
}
