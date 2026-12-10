using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace LanBell
{
    internal sealed class RoomInvite
    {
        internal const int Port = 43672;
        internal readonly IPEndPoint Endpoint;
        internal readonly string Room, Pin, Secret;

        internal RoomInvite(IPEndPoint endpoint, string room, string pin, string secret)
        {
            Endpoint = endpoint; Room = room; Pin = pin; Secret = secret;
        }

#if HOST
        public override string ToString()
        {
            return string.Join("/", "CARE4", Endpoint.ToString(), Room, Pin, Secret);
        }

#else
        internal static RoomInvite Parse(string text)
        {
            var parts = (text ?? "").Trim().Split('/');
            Guid room;
            if (parts.Length != 5 || parts[0] != "CARE4" || !Guid.TryParseExact(parts[2], "N", out room)
                || !Hex(parts[3], 64) || !Hex(parts[4], 64))
                throw new FormatException("邀请格式不正确，请完整复制主机提供的邀请。");
            var target = parts[1].Split(':');
            IPAddress ip; int port;
            if (target.Length != 2 || !IPAddress.TryParse(target[0], out ip) || ip.AddressFamily != AddressFamily.InterNetwork
                || ip.ToString() != target[0] || ip.GetAddressBytes()[0] == 0 || ip.GetAddressBytes()[0] >= 224
                || !int.TryParse(target[1], out port) || port < 1 || port > 65535
#if DEBUG
                || (Program.LocalTest ? !IPAddress.IsLoopback(ip) : port != Port))
#else
                || port != Port)
#endif
                throw new FormatException("邀请地址与当前运行模式不匹配。");
            return new RoomInvite(new IPEndPoint(ip, port), parts[2], parts[3], parts[4]);
        }

        private static bool Hex(string value, int length)
        {
            return value != null && value.Length == length && value.All(Uri.IsHexDigit);
        }

#endif
#if HOST
        internal static IPAddress HostAddress()
        {
            var address = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                    && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .Select(n => n.GetIPProperties())
                .OrderByDescending(n => n.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
                .SelectMany(n => n.UnicastAddresses)
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address))
                .Select(a => a.Address).FirstOrDefault();
            if (address == null) throw new IOException("未找到可用于创建组的 IPv4 网络连接。");
            return address;
        }

#endif
        internal static string Fingerprint(X509Certificate cert)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(cert.GetRawCertData())).Replace("-", "");
        }

#if HOST
        internal static string NewSecret()
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-", "");
        }

        internal static X509Certificate2 CreateCertificate()
        {
            using (var key = new RSACng(2048))
            {
                var request = new CertificateRequest("CN=CareBreakReminder", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                using (var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1)))
                    return new X509Certificate2(cert.Export(X509ContentType.Pfx));
            }
        }
#endif
    }
}
