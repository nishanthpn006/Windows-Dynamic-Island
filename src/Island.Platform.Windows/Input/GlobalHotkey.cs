using Island.Platform.Windows.Windowing;

namespace Island.Platform.Windows.Input;

/// <summary>A system-wide Ctrl+Alt+letter shortcut delivered to one window. Use from its UI thread.</summary>
public sealed class GlobalHotkey : IDisposable
{
    private const int Id = 1;
    private readonly nint _hwnd;
    private readonly Native.SubclassProc _subclassProc;

    public event Action? Pressed;

    /// <summary>False when another program already owns the shortcut.</summary>
    public bool Registered { get; }

    public GlobalHotkey(nint hwnd, char key)
    {
        _hwnd = hwnd;
        _subclassProc = WindowProc;
        Native.SetWindowSubclass(hwnd, _subclassProc, 2, 0);
        Registered = Native.RegisterHotKey(hwnd, Id,
            Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, char.ToUpperInvariant(key));
    }

    private nint WindowProc(nint hwnd, uint msg, nint wParam, nint lParam, nuint id, nuint data)
    {
        if (msg == Native.WM_HOTKEY && wParam == Id)
            Pressed?.Invoke();
        return Native.DefSubclassProc(hwnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (Registered)
            Native.UnregisterHotKey(_hwnd, Id);
        Native.RemoveWindowSubclass(_hwnd, _subclassProc, 2);
    }
}
