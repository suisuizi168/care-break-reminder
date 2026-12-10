using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace LanBell
{
    internal sealed class Adapter
    {
        internal IPAddress Address, Broadcast, Mask;
        internal string Label, InterfaceId;
        internal string Scope { get { return InterfaceId + "/" + Broadcast + "/" + Mask; } }
        internal int InterfaceIndex;
        public override string ToString() { return Label; }
        internal bool Contains(IPAddress ip)
        {
            var a = Address.GetAddressBytes(); var b = ip.GetAddressBytes(); var m = Mask.GetAddressBytes();
            return ip.AddressFamily == AddressFamily.InterNetwork && Enumerable.Range(0,4).All(i => (a[i] & m[i]) == (b[i] & m[i]));
        }
        internal static IEnumerable<Adapter> Available()
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var u in nic.GetIPProperties().UnicastAddresses)
                {
                    if (u.Address.AddressFamily != AddressFamily.InterNetwork || u.IPv4Mask == null) continue;
                    var a = u.Address.GetAddressBytes(); var mask = u.IPv4Mask.GetAddressBytes();
                    for (int i=0; i<4; i++) a[i] |= (byte)~mask[i];
                    yield return new Adapter { InterfaceId=nic.Id, InterfaceIndex=nic.GetIPProperties().GetIPv4Properties().Index, Address=u.Address, Mask=u.IPv4Mask, Broadcast=new IPAddress(a), Label=nic.Name+"  ·  "+u.Address };
                }
            }
        }
    }
}
