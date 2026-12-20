using Island.Core.Notifications;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Island.App.Island;

/// <summary>This session's notifications, newest first. Nothing of them is written anywhere.</summary>
public sealed partial class NotificationListView : UserControl
{
    /// <summary>How many cards fit before the list scrolls.</summary>
    private const int Fit = 3;
    private string _shown = "";

    public NotificationListView() => InitializeComponent();

    public event Action<uint>? DismissRequested;

    public event Action? ClearRequested;

    public void Show(IReadOnlyList<RecentNotification> recent, bool preview)
    {
        var now = DateTimeOffset.UtcNow;
        var rows = recent.Select(r => new NotificationRow(r, preview, now)).ToList();
        // Unchanged rows are left alone, so the list does not jump back to the top.
        string shown = string.Join('\n', rows.Select(r => $"{r.Id}|{r.Name}"));
        if (shown != _shown)
        {
            _shown = shown;
            List.ItemsSource = rows;
        }
        int count = rows.Count;
        Empty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Footer.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        CountText.Text = count > Fit ? $"1–{Fit} of {count}, scroll for more" : count == 1 ? "1 notification" : $"{count} notifications";
    }

    private void OnDismiss(object sender, RoutedEventArgs e) => DismissRequested?.Invoke((uint)((Button)sender).Tag);

    private void OnClear(object sender, RoutedEventArgs e) => ClearRequested?.Invoke();
}
