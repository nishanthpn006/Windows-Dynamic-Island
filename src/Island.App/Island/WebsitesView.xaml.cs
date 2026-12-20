using System.ComponentModel;
using System.Diagnostics;
using Island.Core.Links;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VirtualKey = global::Windows.System.VirtualKey;

namespace Island.App.Island;

/// <summary>Pinned websites. They open in the default browser; nothing is fetched to draw them.</summary>
public sealed partial class WebsitesView : UserControl
{
    private const string Hint = "Type an address, such as example.com";
    private Pins? _pins;
    private bool _live;

    public WebsitesView() => InitializeComponent();

    public Control DefaultFocus => AddSite;

    public TextBox AddressBox => Address;

    internal void Attach(Pins pins) => _pins = pins;

    public void SetLive(bool live)
    {
        if (live == _live)
            return;
        _live = live;
        if (live)
            Show();
    }

    private void Show()
    {
        Tiles.Children.Clear();
        if (_pins is null)
            return;
        for (int n = 0; n < _pins.Sites.Count; n++)
        {
            var tile = Tile(_pins.Sites[n]);
            Grid.SetColumn(tile, n % 3);
            Grid.SetRow(tile, n / 3);
            Tiles.Children.Add(tile);
        }
        if (_pins.Sites.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = "Pin a site and it is one click away.",
                FontSize = 12,
                Opacity = 0.6,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumnSpan(empty, 3);
            Grid.SetRowSpan(empty, 3);
            Tiles.Children.Add(empty);
        }
        AddSite.IsEnabled = _pins.Sites.Count < Pins.MaxSites;
    }

    private Grid Tile(PinnedSite site)
    {
        var letter = new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(13),
            Background = (Brush)Application.Current.Resources["IslandChipIconBrush"],
            Child = new TextBlock
            {
                Text = site.Name[..1].ToUpperInvariant(),
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var name = new TextBlock
        {
            Text = site.Name,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Width = 64,
        };
        var open = new Button
        {
            Style = (Style)Application.Current.Resources["ChipButton"],
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { letter, name } },
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(14),
        };
        AutomationProperties.SetName(open, "Open " + site.Name);
        ToolTipService.SetToolTip(open, site.Url);
        open.Click += (_, _) => Open(site);

        var remove = new Button
        {
            Style = (Style)Application.Current.Resources["IconButton"],
            Width = 20,
            Height = 20,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Content = new FontIcon { Glyph = "\uE711", FontSize = 8, Opacity = 0.5 },
        };
        AutomationProperties.SetName(remove, "Remove " + site.Name);
        remove.Click += (_, _) =>
        {
            _pins!.RemoveSite(site.Url);
            Show();
        };
        return new Grid { Children = { open, remove } };
    }

    private void Open(PinnedSite site)
    {
        try
        {
            // The address was checked to be http or https, so this can only reach a browser.
            Process.Start(new ProcessStartInfo(site.Url) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            Address.PlaceholderText = "Windows could not open that site.";
        }
    }

    private void Add()
    {
        if (_pins is null)
            return;
        if (Address.Text.Length == 0)
        {
            Address.Focus(FocusState.Programmatic);
            return;
        }
        bool added = _pins.AddSite(Address.Text);
        Address.Text = "";
        Address.PlaceholderText = !added ? "Not added. Use a new web address, such as example.com."
            : _pins.SaveFailed ? "The site could not be saved." : Hint;
        if (added)
            Show();
    }

    private void OnAdd(object sender, RoutedEventArgs e) => Add();

    private void OnKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter)
            return;
        Add();
        e.Handled = true;
    }
}
