using Island.Core.Notifications;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace Island.App.Island;

public sealed partial class NotificationView : UserControl
{
    private readonly ImageBytes _icon;

    public NotificationView()
    {
        InitializeComponent();
        _icon = new ImageBytes(Icon, 80);
    }

    public event Action? DismissRequested;
    public event Action<NotificationItem>? OpenRequested;

    private NotificationItem? _item;

    private Storyboard? _countdown;

    /// <summary>With previews off, only who it is from.</summary>
    public void Show(NotificationItem item, bool preview)
    {
        _item = item;
        AppText.Text = item.AppName.Length > 0 ? item.AppName : "Notification";
        TitleText.Text = !preview ? "New notification" : item.Title.Length > 0 ? item.Title : "Notification";
        BodyText.Text = preview && item.Body.Length > 0 ? " · " + item.Body.ReplaceLineEndings(" ") : "";
        AutomationProperties.SetName(Open, $"Open {AppText.Text}: {TitleText.Text}");
        _icon.Show(item.Icon);
        FallbackGlyph.Glyph = item.Glyph ?? "\uEA8F";
        Fallback.Visibility = item.Icon is null ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Shortens the line to nothing over the time the notification has left.</summary>
    public void Countdown(TimeSpan time, bool animated)
    {
        StopCountdown();
        if (!animated)
            return;
        var shrink = new DoubleAnimation { From = 1, To = 0, Duration = time };
        Storyboard.SetTarget(shrink, ProgressScale);
        Storyboard.SetTargetProperty(shrink, "ScaleX");
        _countdown = new Storyboard();
        _countdown.Children.Add(shrink);
        _countdown.Begin();
    }

    /// <summary>The line stays full while the pointer is on the notification.</summary>
    public void StopCountdown()
    {
        _countdown?.Stop();
        _countdown = null;
        ProgressScale.ScaleX = 1;
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        if (_item is { } item)
            OpenRequested?.Invoke(item);
    }

    private void OnDismiss(object sender, RoutedEventArgs e) => DismissRequested?.Invoke();
}
