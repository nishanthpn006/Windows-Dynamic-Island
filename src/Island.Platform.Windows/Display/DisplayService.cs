using System.Runtime.InteropServices;
using Island.Core.Display;
using Island.Core.Layout;
using Island.Platform.Windows.Windowing;
using Microsoft.UI.Dispatching;

namespace Island.Platform.Windows.Display;

public interface IDisplayService
{
    IReadOnlyList<DisplayInfo> Displays { get; }

    /// <summary>Raised once, shortly after monitors, resolution or scaling change, or on resume.</summary>
    event Action? Changed;
}

/// <summary>Lists monitors on demand. Create and use it on the UI thread.</summary>
public sealed class DisplayService : IDisplayService, IDisposable
{
    private readonly IslandWindowInterop _window;
    private readonly DispatcherQueueTimer _settle;

    public event Action? Changed;

    public DisplayService(IslandWindowInterop window, DispatcherQueue queue)
    {
        _window = window;
        // Windows sends these messages in bursts; act once they stop.
        _settle = queue.CreateTimer();
        _settle.Interval = TimeSpan.FromMilliseconds(200);
        _settle.IsRepeating = false;
        _settle.Tick += (_, _) => Changed?.Invoke();
        window.DisplayChanged += Restart;
    }

    public IReadOnlyList<DisplayInfo> Displays
    {
        get
        {
            List<DisplayInfo> displays = [];
            Native.EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
            {
                var info = new Native.MONITORINFOEX { Size = Marshal.SizeOf<Native.MONITORINFOEX>() };
                if (Native.GetMonitorInfo(monitor, ref info))
                {
                    var r = info.Monitor;
                    double scale = Native.GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 ? dpi / 96.0 : 1;
                    displays.Add(new DisplayInfo(Id(info.Device),
                        new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top),
                        scale, (info.Flags & 1) != 0));
                }
                return true;
            }, 0);
            return displays;
        }
    }

    /// <summary>The monitor's interface path survives reconnects, unlike \\.\DISPLAYn.</summary>
    private static string Id(string adapter)
    {
        var device = new Native.DISPLAY_DEVICE { Size = Marshal.SizeOf<Native.DISPLAY_DEVICE>() };
        return Native.EnumDisplayDevices(adapter, 0, ref device, 1) && device.DeviceId.Length > 0
            ? device.DeviceId
            : adapter;
    }

    private void Restart()
    {
        _settle.Stop();
        _settle.Start();
    }

    public void Dispose()
    {
        _window.DisplayChanged -= Restart;
        _settle.Stop();
    }
}
