using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Asteroids.Server;

/// <summary>Finds the addresses that other computers on the same network can use.</summary>
public static class LocalNetwork
{
    public static IReadOnlyList<string> Addresses() =>
    [
        .. NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .Select(n => (Wireless: n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211, Properties: n.GetIPProperties()))
            // Virtual networks inside the computer have no way out, so nobody else can use them.
            .Where(n => n.Properties.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
            .OrderByDescending(n => n.Wireless)
            .SelectMany(n => n.Properties.UnicastAddresses)
            .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => a.Address.ToString())
            .Distinct(),
    ];
}
