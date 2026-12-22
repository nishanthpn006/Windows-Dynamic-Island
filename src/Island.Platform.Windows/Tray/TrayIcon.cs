using System.Runtime.InteropServices;
using Island.Platform.Windows.Windowing;

namespace Island.Platform.Windows.Tray;

/// <summary>The notification-area icon and its menu. Create and use on a UI thread.</summary>
public sealed class TrayIcon : IDisposable
{
    private const uint CallbackMessage = Native.WM_APP + 1;
    private const int Settings = 1, Toggle = 2, Quit = 3, StopRecording = 4;

    private readonly nint _hwnd;
    private readonly Native.SubclassProc _subclassProc; // held so the GC keeps the callback alive
    private readonly uint _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    private readonly Func<bool> _islandHidden, _recording;

    public event Action? SettingsRequested;
    public event Action? ToggleRequested;
    public event Action? QuitRequested;
    public event Action? StopRecordingRequested;

    /// <summary>False while there is no taskbar to hold the icon.</summary>
    public bool Added { get; private set; }

    public event Action<bool>? Placed;

    public TrayIcon(Func<bool> islandHidden, Func<bool> recording)
    {
        (_islandHidden, _recording) = (islandHidden, recording);
        // A hidden top-level window of its own: message-only windows never hear TaskbarCreated.
        _hwnd = Native.CreateWindowEx(0x80 /* toolwindow */, "STATIC", "IslandTray", 0, 0, 0, 0, 0, 0, 0, 0, 0);
        _subclassProc = WindowProc;
        Native.SetWindowSubclass(_hwnd, _subclassProc, 3, 0);
    }

    public void Show()
    {
        var data = Data();
        data.Flags = Native.NIF_MESSAGE | Native.NIF_ICON | Native.NIF_TIP | Native.NIF_SHOWTIP;
        data.CallbackMessage = CallbackMessage;
        // 32512 is where the build puts the exe's own icon; the system's generic one is the fallback.
        int small = Native.GetSystemMetrics(49 /* SM_CXSMICON */);
        data.Icon = Native.LoadImage(Native.GetModuleHandle(null), 32512, 1 /* IMAGE_ICON */, small, small, 0x8000 /* LR_SHARED */);
        if (data.Icon == 0) data.Icon = Native.LoadIcon(0, 32512);
        data.Tip = "Dynamic Island";
        Native.Shell_NotifyIcon(Native.NIM_DELETE, ref data); // adding over an existing icon fails
        Added = Native.Shell_NotifyIcon(Native.NIM_ADD, ref data);
        data.Version = 4; // keyboard selection and menu messages
        Native.Shell_NotifyIcon(Native.NIM_SETVERSION, ref data);
        Placed?.Invoke(Added);
    }

    private Native.NOTIFYICONDATA Data() => new()
    {
        Size = Marshal.SizeOf<Native.NOTIFYICONDATA>(),
        Window = _hwnd,
        Id = 1,
        Tip = "",
        Info = "",
        InfoTitle = "",
    };

    private nint WindowProc(nint hwnd, uint msg, nint wParam, nint lParam, nuint id, nuint data)
    {
        if (msg == _taskbarCreated)
        {
            Show(); // Explorer restarted and forgot every icon
        }
        else if (msg == CallbackMessage)
        {
            uint what = (uint)(lParam & 0xFFFF);
            if (what is Native.NIN_SELECT or Native.NIN_KEYSELECT)
                SettingsRequested?.Invoke();
            else if (what == Native.WM_CONTEXTMENU)
                ShowMenu((short)(wParam & 0xFFFF), (short)((wParam >> 16) & 0xFFFF));
            return 0;
        }
        return Native.DefSubclassProc(hwnd, msg, wParam, lParam);
    }

    private void ShowMenu(int x, int y)
    {
        nint menu = Native.CreatePopupMenu();
        if (_recording()) // the island may be hidden behind a full-screen app
            Native.AppendMenu(menu, Native.MF_STRING, StopRecording, "Stop &recording");
        Native.AppendMenu(menu, Native.MF_STRING, Settings, "&Settings");
        Native.AppendMenu(menu, Native.MF_STRING, Toggle, _islandHidden() ? "S&how island" : "&Hide island");
        Native.AppendMenu(menu, Native.MF_SEPARATOR, 0, null);
        Native.AppendMenu(menu, Native.MF_STRING, Quit, "&Quit");

        Native.SetForegroundWindow(_hwnd); // or the menu would not close on an outside click
        int choice = Native.TrackPopupMenu(menu, Native.TPM_RETURNCMD | Native.TPM_RIGHTBUTTON, x, y, 0, _hwnd, 0);
        Native.DestroyMenu(menu);

        (choice switch { Settings => SettingsRequested, Toggle => ToggleRequested, Quit => QuitRequested,
            StopRecording => StopRecordingRequested, _ => null })?
            .Invoke();
    }

    public void Dispose()
    {
        var data = Data();
        Native.Shell_NotifyIcon(Native.NIM_DELETE, ref data);
        Native.RemoveWindowSubclass(_hwnd, _subclassProc, 3);
        Native.DestroyWindow(_hwnd);
    }
}
