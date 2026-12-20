using Windows.Devices.Radios;

namespace Island.Platform.Windows.Controls;

/// <summary>Whether Wi-Fi and Bluetooth are on. It only reads; turning them on or off is left to Windows.</summary>
public static class RadioStates
{
    /// <summary>Null where there is no such radio, or Windows will not say.</summary>
    public static async Task<(bool? Wifi, bool? Bluetooth)> ReadAsync()
    {
        try
        {
            var radios = await Radio.GetRadiosAsync();
            return (On(RadioKind.WiFi), On(RadioKind.Bluetooth));

            bool? On(RadioKind kind)
            {
                var found = radios.Where(r => r.Kind == kind).ToList();
                return found.Count == 0 ? null : found.Any(r => r.State == RadioState.On);
            }
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            return (null, null);
        }
    }
}
