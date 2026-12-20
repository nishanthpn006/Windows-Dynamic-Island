using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Island.App.Island;

/// <summary>Moves a sideways row of cards with the wheel and with a round button at each end.</summary>
internal sealed class CardRowScroll
{
    private const double Step = 288; // two cards and their gaps
    private readonly ListView _list;
    private readonly Button _back, _next;
    private ScrollViewer? _viewer;

    /// <summary>Set while motion is reduced, so the row jumps instead of gliding.</summary>
    public static bool Still { get; set; }

    public CardRowScroll(ListView list, Button back, Button next)
    {
        (_list, _back, _next) = (list, back, next);
        back.Visibility = next.Visibility = Visibility.Collapsed;
        back.Click += (_, _) => By(-Step);
        next.Click += (_, _) => By(Step);
        list.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(OnWheel), true);
        list.LayoutUpdated += (_, _) => Update();
    }

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        By(-e.GetCurrentPoint(_list).Properties.MouseWheelDelta);
        e.Handled = true;
    }

    private void By(double distance)
    {
        if (_viewer is { } viewer)
            viewer.ChangeView(viewer.HorizontalOffset + distance, null, null, Still);
    }

    private void Update()
    {
        if (_viewer is null)
        {
            _viewer = Find(_list);
            if (_viewer is null)
                return;
            _viewer.ViewChanged += (_, _) => Update();
        }
        Set(_back, _viewer.HorizontalOffset > 1);
        Set(_next, _viewer.HorizontalOffset < _viewer.ScrollableWidth - 1);

        static void Set(Button button, bool show)
        {
            var visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (button.Visibility != visibility) // writing it again would ask for another layout pass
                button.Visibility = visibility;
        }
    }

    private static ScrollViewer? Find(DependencyObject from)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
        {
            var child = VisualTreeHelper.GetChild(from, i);
            if (child is ScrollViewer viewer)
                return viewer;
            if (Find(child) is { } found)
                return found;
        }
        return null;
    }
}
