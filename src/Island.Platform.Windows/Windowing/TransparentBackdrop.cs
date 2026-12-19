using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Island.Platform.Windows.Windowing;

/// <summary>A fully transparent system backdrop, so only XAML content is drawn.</summary>
internal sealed class TransparentBackdrop : SystemBackdrop
{
    private global::Windows.UI.Composition.Compositor? _compositor;

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(target, xamlRoot);
        Native.EnsureSystemDispatcherQueue();
        _compositor ??= new global::Windows.UI.Composition.Compositor();
        target.SystemBackdrop = _compositor.CreateColorBrush(global::Windows.UI.Color.FromArgb(0, 0, 0, 0));
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        target.SystemBackdrop = null;
        base.OnTargetDisconnected(target);
    }
}
