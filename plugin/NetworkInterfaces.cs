using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace RhinoMCPPlugin
{
    /// <summary>
    /// Enumerates the machine's usable IPv4 interfaces for the bind picker.
    /// Rhino-independent, but OS/network dependent, so it is not unit-tested;
    /// the pure shaping of its output lives in <see cref="BindHost"/>.
    /// </summary>
    public static class NetworkInterfaces
    {
        public static IReadOnlyList<NicInfo> Ipv4()
        {
            var result = new List<NicInfo>();
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up)
                    continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;

                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    var ip = ua.Address;
                    if (ip.AddressFamily != AddressFamily.InterNetwork)
                        continue;
                    if (IPAddress.IsLoopback(ip))
                        continue;

                    // Skip APIPA / link-local 169.254.x.x — not useful to bind to.
                    var b = ip.GetAddressBytes();
                    if (b[0] == 169 && b[1] == 254)
                        continue;

                    result.Add(new NicInfo(ni.Name, ip.ToString()));
                }
            }
            return result;
        }
    }
}
