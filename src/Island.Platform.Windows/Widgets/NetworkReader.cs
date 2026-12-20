using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Island.Core.Widgets;

namespace Island.Platform.Windows.Widgets;

/// <summary>
/// Byte counters of the interface Windows would use to reach the internet. Only counters are read:
/// no traffic is looked at, and nothing is sent.
/// </summary>
public sealed class NetworkReader : IDisposable
{
    private volatile bool _stale = true;
    private NetworkInterface? _interface;

    public NetworkReader() => NetworkChange.NetworkAddressChanged += OnChanged;

    /// <summary>Null when there is no connection. One caller at a time.</summary>
    public NetworkSample? Read()
    {
        try
        {
            if (_stale)
            {
                _stale = false;
                _interface = Choose();
            }
            if (_interface is not { } chosen)
                return null;
            var statistics = chosen.GetIPStatistics();
            return new(chosen.Id, chosen.Name, Kind(chosen.NetworkInterfaceType),
                statistics.BytesReceived, statistics.BytesSent,
                TimeSpan.FromMilliseconds(Environment.TickCount64)); // counts time asleep, so that gap shows
        }
        catch (NetworkInformationException)
        {
            _stale = true; // the interface went away mid-read
            return null;
        }
    }

    public void Dispose() => NetworkChange.NetworkAddressChanged -= OnChanged;

    private void OnChanged(object? sender, EventArgs e) => _stale = true;

    private static NetworkInterface? Choose()
    {
        var up = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .ToList();
        // The route to a public address; only the routing table is consulted. It follows a VPN, which may
        // list no gateway of its own.
        return GetBestInterface(0x08080808, out uint best) == 0
            && up.FirstOrDefault(n => Index(n) == best) is { } routed
                ? routed
                : up.FirstOrDefault(n => n.GetIPProperties().GatewayAddresses.Count > 0);

        static uint? Index(NetworkInterface n) =>
            n.Supports(NetworkInterfaceComponent.IPv4) ? (uint?)n.GetIPProperties().GetIPv4Properties().Index : null;
    }

    private static string Kind(NetworkInterfaceType type) => type switch
    {
        NetworkInterfaceType.Wireless80211 => "Wi-Fi",
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet => "Ethernet",
        NetworkInterfaceType.Wwanpp or NetworkInterfaceType.Wwanpp2 => "Mobile",
        _ => "Other",
    };

    [DllImport("iphlpapi.dll")] private static extern int GetBestInterface(uint destination, out uint index);
}
