using Island.Core.Layout;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace Island.Platform.Windows.Windowing;

/// <summary>The island window as the rest of the app sees it. Regions are relative to the window.</summary>
public interface IIslandWindow
{
    void Show();
    void Hide();
    void SetBounds(PixelRect bounds);
    void SetInteractiveRegion(PixelRect region);
}

/// <summary>Turns a WinUI window into a borderless, transparent, topmost, non-activating surface.</summary>
public sealed class IslandWindowInterop : IIslandWindow
{
    private readonly Window _window;
    private readonly nint _hwnd;
    private readonly Native.SubclassProc _subclassProc; // held so the GC keeps the callback alive

    /// <summary>Raised when the display arrangement or DPI changes, or the machine resumes.</summary>
    public event Action? DisplayChanged;

    /// <summary>The mouse moved, anywhere on the desktop. Raised only after <see cref="WatchMouse"/>.</summary>
    public event Action? MouseMoved;

    public IslandWindowInterop(Window window)
    {
        _window = window;
        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        _subclassProc = WindowProc;
        Configure();
    }

    public nint Handle => _hwnd;
    public double Scale => Native.GetDpiForWindow(_hwnd) / 96.0;

    public PixelRect Bounds => new(
        _window.AppWindow.Position.X, _window.AppWindow.Position.Y,
        _window.AppWindow.Size.Width, _window.AppWindow.Size.Height);

    public static (int X, int Y)? CursorPosition =>
        Native.GetCursorPos(out var point) ? (point.X, point.Y) : null;

    /// <summary>
    /// Asks Windows to report mouse input even while the pointer is over another window. Nothing runs while
    /// the mouse is still, and nothing sits in the system's input path as a hook would.
    /// </summary>
    public bool WatchMouse() => Native.RegisterRawInputDevices(
        [new() { UsagePage = 1, Usage = 2, Flags = Native.RIDEV_INPUTSINK, Target = _hwnd }],
        1, (uint)System.Runtime.InteropServices.Marshal.SizeOf<Native.RAWINPUTDEVICE>());

    public static bool MouseButtonDown =>
        Native.GetAsyncKeyState(0x01) < 0 || Native.GetAsyncKeyState(0x02) < 0;

    private nint _previousForeground;

    /// <summary>Lets the window take the keyboard, remembering who had it. Call from a hotkey.</summary>
    public void TakeFocus()
    {
        nint foreground = Native.GetForegroundWindow();
        if (foreground != _hwnd)
            _previousForeground = foreground;
        SetActivatable(true);
        Native.SetForegroundWindow(_hwnd);
        _window.Activate();
    }

    /// <summary>Gives the keyboard back, unless the user has already moved on to something else.</summary>
    public void ReturnFocus()
    {
        if (_previousForeground != 0 && Native.GetForegroundWindow() == _hwnd)
            Native.SetForegroundWindow(_previousForeground);
        _previousForeground = 0;
        SetActivatable(false);
    }

    private void SetActivatable(bool activatable)
    {
        long style = Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE);
        style = activatable ? style & ~Native.WS_EX_NOACTIVATE : style | Native.WS_EX_NOACTIVATE;
        Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, (nint)style);
    }

    public bool IsTopmost => (Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE) & 0x8 /* WS_EX_TOPMOST */) != 0;

    /// <summary>Back above other windows, without taking the keyboard.</summary>
    public void Raise() => Native.SetWindowPos(_hwnd, -1 /* HWND_TOPMOST */, 0, 0, 0, 0,
        Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);

    public void Show()
    {
        _window.AppWindow.Show(activateWindow: false);
        // Showing without activating can leave the window under other topmost ones.
        Raise();
    }

    public void Hide() => _window.AppWindow.Hide();

    public void SetBounds(PixelRect bounds) =>
        _window.AppWindow.MoveAndResize(new(bounds.X, bounds.Y, bounds.Width, bounds.Height));

    public void SetInteractiveRegion(PixelRect region)
    {
        nint handle = Native.CreateRectRgn(region.X, region.Y, region.X + region.Width, region.Y + region.Height);

        // On success the system owns the region; delete it only on failure.
        if (Native.SetWindowRgn(_hwnd, handle, true) == 0)
            Native.DeleteObject(handle);
    }

    private void Configure()
    {
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
        _window.AppWindow.SetPresenter(presenter);
        _window.AppWindow.IsShownInSwitchers = false;

        long style = Native.GetWindowLongPtr(_hwnd, Native.GWL_STYLE);
        style = (style & ~(Native.WS_CAPTION | Native.WS_THICKFRAME | Native.WS_BORDER | Native.WS_DLGFRAME))
            | Native.WS_POPUP;
        Native.SetWindowLongPtr(_hwnd, Native.GWL_STYLE, (nint)style);

        long exStyle = Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE);
        exStyle = (exStyle & ~Native.WS_EX_WINDOWEDGE) | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
        Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, (nint)exStyle);

        Native.SetWindowSubclass(_hwnd, _subclassProc, 1, 0);

        int noRounding = 1;                        // DWMWCP_DONOTROUND
        int noBorder = unchecked((int)0xFFFFFFFE); // DWMWA_COLOR_NONE
        Native.DwmSetWindowAttribute(_hwnd, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref noRounding, sizeof(int));
        Native.DwmSetWindowAttribute(_hwnd, Native.DWMWA_BORDER_COLOR, ref noBorder, sizeof(int));

        // An off-screen blur region makes DWM honour per-pixel alpha without blurring anything.
        var margins = new Native.MARGINS();
        Native.DwmExtendFrameIntoClientArea(_hwnd, ref margins);
        nint empty = Native.CreateRectRgn(-2, -2, -1, -1);
        var blur = new Native.DWM_BLURBEHIND { Flags = 0x1 | 0x2, Enable = 1, Region = empty };
        int result = Native.DwmEnableBlurBehindWindow(_hwnd, ref blur);
        Native.DeleteObject(empty);
        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(result);

        _window.SystemBackdrop = new TransparentBackdrop();
        Native.SetWindowPos(_hwnd, 0, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED);
    }

    private nint WindowProc(nint hwnd, uint msg, nint wParam, nint lParam, nuint id, nuint data)
    {
        switch (msg)
        {
            case Native.WM_INPUT:
                MouseMoved?.Invoke();
                break; // DefSubclassProc releases the input
            case Native.WM_NCCALCSIZE when wParam != 0:
                return 0; // client area = whole window, so no frame line is drawn
            case Native.WM_ERASEBKGND:
                Native.GetClientRect(hwnd, out var rect);
                Native.FillRect(wParam, ref rect, Native.GetStockObject(4)); // BLACK_BRUSH = zero alpha
                return 1;
            case Native.WM_DISPLAYCHANGE:
            case Native.WM_DPICHANGED:
                _window.DispatcherQueue.TryEnqueue(() => DisplayChanged?.Invoke());
                break;
            case Native.WM_POWERBROADCAST
                when wParam is Native.PBT_APMRESUMEAUTOMATIC or Native.PBT_APMRESUMESUSPEND:
                _window.DispatcherQueue.TryEnqueue(() => DisplayChanged?.Invoke());
                break;
        }
        return Native.DefSubclassProc(hwnd, msg, wParam, lParam);
    }
}
