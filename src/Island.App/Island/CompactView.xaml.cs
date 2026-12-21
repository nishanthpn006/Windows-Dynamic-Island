using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Island.App.Island;

/// <summary>
/// What a closed island that has to show itself shows: a recording in progress.
/// </summary>
public sealed partial class CompactView : UserControl
{
    public CompactView() => InitializeComponent();

    /// <summary>Null when not recording.</summary>
    public void ShowRecording(string? elapsed)
    {
        Recording.Visibility = elapsed is null ? Visibility.Collapsed : Visibility.Visible;
        RecordingText.Text = elapsed ?? "";
    }
}
