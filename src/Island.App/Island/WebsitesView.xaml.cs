using System.ComponentModel;
using System.Diagnostics;
using Island.Core.Links;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using VirtualKey = global::Windows.System.VirtualKey;

namespace Island.App.Island;

/// <summary>Pinned websites as cards. They open in the default browser; icons come from each site.</summary>
public sealed partial class WebsitesView : UserControl
{
    private const string Hint = "Pin any site: one click away.";
    private Pins? _pins;
    private SiteIcons? _icons;
    private bool _live;

    public WebsitesView()
    {
        InitializeComponent();
        Footer.Text = Hint;
    }

    /// <summary>The island does not take the keyboard by itself, so the window must be asked.</summary>
    public event Action? TypingRequested;

    public Control DefaultFocus { get; private set; } = null!;

    public TextBox AddressBox => Address;

    internal void Attach(Pins pins, SiteIcons icons)
    {
        (_pins, _icons) = (pins, icons);
        Show();
    }

    public void SetLive(bool live)
    {
        if (live == _live)
            return;
        _live = live;
        if (live)
            Show();
        else
            Close("");
    }

    /// <summary>The pins were changed somewhere else, or how many may be pinned was.</summary>
    public void Reload() => Show();

    private void Show()
    {
        Tiles.Children.Clear();
        if (_pins is null)
            return;
        for (int n = 0; n < _pins.Sites.Count; n++)
            Place(Card(_pins.Sites[n]), n);
        var add = AddCard();
        if (_pins.Sites.Count < _pins.SiteLimit)
            Place(add, _pins.Sites.Count);
        DefaultFocus = _pins.Sites.Count < _pins.SiteLimit ? add : (Button)((Grid)Tiles.Children[0]).Children[0];
    }

    private void Place(FrameworkElement card, int n)
    {
        Grid.SetColumn(card, n % 3);
        Grid.SetRow(card, n / 3);
        Tiles.Children.Add(card);
    }

    private static Button Wide(object content, string name) => Named(new Button
    {
        Style = (Style)Application.Current.Resources["ChipButton"],
        Content = content,
        Padding = new Thickness(8, 4, 6, 4),
        HorizontalAlignment = HorizontalAlignment.Stretch,
        VerticalAlignment = VerticalAlignment.Stretch,
        CornerRadius = new CornerRadius(14),
    }, name);

    private static Button Named(Button button, string name)
    {
        AutomationProperties.SetName(button, name);
        return button;
    }

    private Button AddCard()
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                new FontIcon { Glyph = "\uE710", FontSize = 11 },
                new TextBlock { Text = "Add a site", FontSize = 11, VerticalAlignment = VerticalAlignment.Center },
            },
        };
        var add = Wide(content, "Add a site");
        add.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var outline = new Rectangle
        {
            Stroke = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(70, 255, 255, 255)),
            StrokeDashArray = [3, 3],
            RadiusX = 14,
            RadiusY = 14,
            IsHitTestVisible = false,
        };
        AutomationProperties.SetAutomationId(add, "AddSite");
        add.Content = content;
        // The dashes sit inside the button so they grow and dim with it.
        add.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        add.VerticalContentAlignment = VerticalAlignment.Stretch;
        add.Padding = new Thickness(0);
        content.HorizontalAlignment = HorizontalAlignment.Center;
        content.VerticalAlignment = VerticalAlignment.Center;
        add.Content = new Grid { Children = { outline, content } };
        add.Click += (_, _) =>
        {
            Footer.Visibility = Visibility.Collapsed;
            Address.Visibility = Visibility.Visible;
            Address.UpdateLayout();
            TypingRequested?.Invoke();
        };
        return add;
    }

    private Grid Card(PinnedSite site)
    {
        var letter = new TextBlock
        {
            Text = site.Title[..1].ToUpperInvariant(),
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var picture = new Image { Width = 20, Height = 20 };
        var icon = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            Background = (Brush)Application.Current.Resources["IslandChipIconBrush"],
            Child = new Grid { Children = { letter, picture } },
        };
        Picture(site, picture, letter);
        var words = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Line(site.Title, 11.5, 1),
                Line(site.Name, 9.5, 0.55),
            },
        };
        var row = new Grid { ColumnSpacing = 7 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(words, 1);
        row.Children.Add(icon);
        row.Children.Add(words);
        var open = Wide(row, "Open " + site.Name);
        open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        ToolTipService.SetToolTip(open, site.Url);
        open.Click += (_, _) => Open(site);

        var remove = Named(new Button
        {
            Style = (Style)Application.Current.Resources["IconButton"],
            Width = 18,
            Height = 18,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Content = new FontIcon { Glyph = "\uE711", FontSize = 8, Opacity = 0.5 },
        }, "Remove " + site.Name);
        remove.Click += (_, _) =>
        {
            _pins!.RemoveSite(site.Url);
            if (_pins.Sites.All(s => new Uri(s.Url).Authority != new Uri(site.Url).Authority))
                _icons?.Forget(site);
            Show();
        };
        return new Grid { Children = { open, remove } };
    }

    private static TextBlock Line(string text, double size, double opacity) => new()
    {
        Text = text,
        FontSize = size,
        Opacity = opacity,
        TextTrimming = TextTrimming.CharacterEllipsis,
        MaxLines = 1,
    };

    /// <summary>The letter stays until a picture has been read.</summary>
    private async void Picture(PinnedSite site, Image picture, TextBlock letter)
    {
        if (_icons is null || await _icons.GetAsync(site) is not { } file)
            return;
        var bitmap = new BitmapImage { DecodePixelWidth = 40 };
        bitmap.ImageOpened += (_, _) => letter.Visibility = Visibility.Collapsed;
        bitmap.UriSource = new Uri(file);
        picture.Source = bitmap;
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
            Footer.Text = "Windows could not open that site.";
        }
    }

    private void Add()
    {
        if (_pins is null || Address.Text.Length == 0)
            return;
        bool added = _pins.AddSite(Address.Text);
        Close(!added ? "Not added. Use a new web address, such as example.com."
            : _pins.SaveFailed ? "The site could not be saved." : "");
        if (added)
            Show();
    }

    private void Close(string message)
    {
        Address.Text = "";
        Address.Visibility = Visibility.Collapsed;
        Footer.Visibility = Visibility.Visible;
        Footer.Text = message.Length > 0 ? message : Hint;
    }

    private void OnLeft(object sender, RoutedEventArgs e)
    {
        if (Address.Text.Length == 0)
            Close("");
    }

    private void OnKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter)
            return;
        Add();
        e.Handled = true;
    }
}
