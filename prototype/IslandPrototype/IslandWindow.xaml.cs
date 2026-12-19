using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace IslandPrototype;

public sealed partial class IslandWindow : Window
{
    // Sizes are in DIPs. The window never resizes; only the pill inside it does.
    private const double CollapsedWidth = 200, CollapsedHeight = 36, ExpandedWidth = 420, ExpandedHeight = 160;
    private const double TopGap = 8, Slack = 8;
    private const double WindowWidth = ExpandedWidth + 40, WindowHeight = TopGap + ExpandedHeight + 32;

    private readonly Options _options;
    private readonly nint _hwnd;
    private readonly Native.SubclassProc _subclassProc; // held so the GC keeps the callback alive
    private readonly Spring _spring = new();
    private readonly DispatcherQueueTimer _openTimer, _closeTimer;
    private readonly Stopwatch _clock = new();
    private double _lastFrame, _longestGap;
    private int _frames;
    private bool _animating;
    private DispatcherQueueTimer? _selfTestTimer;

    public IslandWindow(Options options)
    {
        _options = options;
        InitializeComponent();
        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        _subclassProc = WindowProc;
        _openTimer = CreateOneShot(80, () => SetExpanded(true));
        _closeTimer = CreateOneShot(300, () => SetExpanded(false));
        ConfigureWindow();
    }

    public void ShowIsland()
    {
        Position();
        SetRegion(CollapsedWidth, CollapsedHeight);
        AppWindow.Show(activateWindow: false);
        Log($"shown hwnd={_hwnd} dpi={Native.GetDpiForWindow(_hwnd)}");
        if (_options.SelfTest)
            StartSelfTest();
    }

    private void ConfigureWindow()
    {
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;

        long style = Native.GetWindowLongPtr(_hwnd, Native.GWL_STYLE);
        style = (style & ~(Native.WS_CAPTION | Native.WS_THICKFRAME | Native.WS_BORDER | Native.WS_DLGFRAME)) | Native.WS_POPUP;
        Native.SetWindowLongPtr(_hwnd, Native.GWL_STYLE, (nint)style);

        long exStyle = Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE);
        exStyle = (exStyle & ~Native.WS_EX_WINDOWEDGE) | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
        Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, (nint)exStyle);

        Native.SetWindowSubclass(_hwnd, _subclassProc, 1, 0);

        int noRounding = 1;                  // DWMWCP_DONOTROUND
        int noBorder = unchecked((int)0xFFFFFFFE); // DWMWA_COLOR_NONE
        Native.DwmSetWindowAttribute(_hwnd, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref noRounding, sizeof(int));
        Native.DwmSetWindowAttribute(_hwnd, Native.DWMWA_BORDER_COLOR, ref noBorder, sizeof(int));

        // An off-screen blur region makes DWM honour per-pixel alpha without blurring anything.
        var margins = new Native.MARGINS();
        Native.DwmExtendFrameIntoClientArea(_hwnd, ref margins);
        nint empty = Native.CreateRectRgn(-2, -2, -1, -1);
        var blur = new Native.DWM_BLURBEHIND { Flags = 0x1 | 0x2, Enable = 1, Region = empty };
        int hr = Native.DwmEnableBlurBehindWindow(_hwnd, ref blur);
        Native.DeleteObject(empty);
        Log($"DwmEnableBlurBehindWindow hr=0x{hr:X8}");

        SystemBackdrop = new TransparentBackdrop();
        Native.SetWindowPos(_hwnd, 0, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED);
    }

    private nint WindowProc(nint hwnd, uint msg, nint wParam, nint lParam, nuint id, nuint data)
    {
        switch (msg)
        {
            case Native.WM_NCCALCSIZE when wParam != 0:
                return 0; // client area = whole window, so no frame line is drawn
            case Native.WM_ERASEBKGND:
                Native.GetClientRect(hwnd, out var rect);
                Native.FillRect(wParam, ref rect, Native.GetStockObject(4)); // BLACK_BRUSH = zero alpha
                return 1;
            case Native.WM_DISPLAYCHANGE:
            case Native.WM_DPICHANGED:
                DispatcherQueue.TryEnqueue(() =>
                {
                    Position();
                    SetRegion(Pill.Width, Pill.Height);
                });
                break;
        }
        return Native.DefSubclassProc(hwnd, msg, wParam, lParam);
    }

    private double Scale => Native.GetDpiForWindow(_hwnd) / 96.0;

    private void Position()
    {
        var screen = DisplayArea.Primary.OuterBounds;
        int width = (int)Math.Round(WindowWidth * Scale);
        int height = (int)Math.Round(WindowHeight * Scale);
        AppWindow.MoveAndResize(new(screen.X + (screen.Width - width) / 2, screen.Y, width, height));
        Log($"screen={screen.X},{screen.Y},{screen.Width}x{screen.Height} window={AppWindow.Position.X},{AppWindow.Position.Y},{width}x{height}");
    }

    /// <summary>Limits drawing and hit-testing to the pill so clicks elsewhere reach other apps.</summary>
    private void SetRegion(double pillWidth, double pillHeight)
    {
        if (_options.NoRegion)
            return;

        double scale = Scale;
        double windowWidth = Math.Round(WindowWidth * scale);
        double half = (pillWidth / 2 + Slack) * scale;
        nint region = Native.CreateRectRgn(
            (int)Math.Floor(windowWidth / 2 - half), 0,
            (int)Math.Ceiling(windowWidth / 2 + half), (int)Math.Ceiling((TopGap + pillHeight + Slack) * scale));

        // On success the system owns the region; delete it only on failure.
        if (Native.SetWindowRgn(_hwnd, region, true) == 0)
        {
            Native.DeleteObject(region);
            Log("SetWindowRgn failed");
        }
    }

    private void OnPillEntered(object sender, PointerRoutedEventArgs e)
    {
        Log("pointer entered");
        _closeTimer.Stop();
        _openTimer.Start();
    }

    private void OnPillExited(object sender, PointerRoutedEventArgs e)
    {
        Log("pointer exited");
        _openTimer.Stop();
        _closeTimer.Start();
    }

    private void OnQuit(object sender, RoutedEventArgs e) => Close();

    private void SetExpanded(bool expanded)
    {
        double target = expanded ? 1 : 0;
        if (_spring.Target == target)
            return;

        _spring.Target = target;
        Details.IsHitTestVisible = expanded;
        SetRegion(ExpandedWidth, ExpandedHeight); // full size for the whole transition
        if (_animating)
            return;

        _animating = true;
        _frames = 0;
        _lastFrame = _longestGap = 0;
        _clock.Restart();
        CompositionTarget.Rendering += OnFrame; // subscribed only while moving
    }

    private void OnFrame(object? sender, object e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double delta = now - _lastFrame;
        _lastFrame = now;
        if (_frames++ > 0)
            _longestGap = Math.Max(_longestGap, delta);

        _spring.Advance(delta);
        Apply(_spring.Value);

        if (!_spring.IsSettled)
            return;

        CompositionTarget.Rendering -= OnFrame;
        _animating = false;
        if (_spring.Target == 0)
            SetRegion(CollapsedWidth, CollapsedHeight);
        Log($"animation to {_spring.Target}: {_frames} frames in {now * 1000:F0} ms, " +
            $"avg {_frames / now:F0} fps, longest gap {_longestGap * 1000:F1} ms");
    }

    private void Apply(double p)
    {
        Pill.Width = Lerp(CollapsedWidth, ExpandedWidth, p);
        Pill.Height = Math.Max(0, Lerp(CollapsedHeight, ExpandedHeight, p));
        Pill.CornerRadius = new CornerRadius(Math.Max(0, Lerp(18, 32, p)));
        Details.Opacity = Math.Clamp((p - 0.5) * 2, 0, 1);
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private DispatcherQueueTimer CreateOneShot(int milliseconds, Action action)
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => action();
        return timer;
    }

    /// <summary>Toggles the island ten times so animation timing can be logged.</summary>
    private void StartSelfTest()
    {
        int toggles = 0;
        _selfTestTimer = DispatcherQueue.CreateTimer();
        _selfTestTimer.Interval = TimeSpan.FromSeconds(1);
        _selfTestTimer.Tick += (timer, _) =>
        {
            SetExpanded(toggles % 2 == 0);
            if (++toggles < 10)
                return;
            timer.Stop();
            Log("selftest done");
        };
        _selfTestTimer.Start();
    }

    private void Log(string message)
    {
        if (_options.LogPath is null)
            return;
        File.AppendAllText(_options.LogPath, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
    }
}
