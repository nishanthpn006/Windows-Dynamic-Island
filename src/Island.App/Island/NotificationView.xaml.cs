using Island.Core.Notifications;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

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

    public Control DefaultFocus => Dismiss;

    /// <summary>With previews off, only who it is from.</summary>
    public void Show(NotificationItem item, bool preview)
    {
        AppText.Text = item.AppName.Length > 0 ? item.AppName : "Notification";
        TitleText.Text = !preview ? "New notification" : item.Title.Length > 0 ? item.Title : "Notification";
        BodyText.Text = preview && item.Body.Length > 0 ? " · " + item.Body.ReplaceLineEndings(" ") : "";
        _icon.Show(item.Icon);
        Fallback.Visibility = item.Icon is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnDismiss(object sender, RoutedEventArgs e) => DismissRequested?.Invoke();
}
