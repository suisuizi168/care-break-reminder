#if HOST
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace LanBell
{
    internal sealed partial class Network
    {
        private readonly Dictionary<string, RoomLink> guests = new Dictionary<string, RoomLink>();
        private int roomCapacity;
        private TcpListener listener;
        private X509Certificate2 certificate;
        internal string Invitation { get { return Online ? invite.ToString() : null; } }
        internal RoomMember[] Members = new RoomMember[0];
        internal long LastTime { get; private set; }
        internal string LastSender { get; private set; }
        private RoomLink[] Links { get { return guests.Values.ToArray(); } }
        private const string Farewell = "end";

        internal async Task Host()
        {
#if DEBUG
            IPAddress address = Program.LocalTest ? IPAddress.Loopback : RoomInvite.HostAddress();
            int port = Program.LocalTest ? 0 : RoomInvite.Port;
#else
            IPAddress address = RoomInvite.HostAddress();
            const int port = RoomInvite.Port;
#endif
            roomCapacity = profile.Data.RoomCapacity;
            var generated = await Task.Run(() => RoomInvite.CreateCertificate());
            if (closing) { generated.Dispose(); throw new OperationCanceledException(); }
            certificate = generated;
            listener = new TcpListener(address, port);
            listener.Server.ExclusiveAddressUse = true;
            listener.Start(16);
            invite = new RoomInvite((IPEndPoint)listener.LocalEndpoint, Guid.NewGuid().ToString("N"),
                RoomInvite.Fingerprint(certificate), RoomInvite.NewSecret());
            State = RoomState.Hosting;
            UpdateRoster(); AcceptGuests(); Heartbeat();
        }

        private async void AcceptGuests()
        {
            try
            {
                while (!closing)
                {
                    var socket = await listener.AcceptTcpClientAsync();
                    if (closing || handshakes.Count >= 8) { socket.Close(); continue; }
                    handshakes.Add(socket);
                    ServeGuest(socket);
                }
            }
            catch (Exception) { if (!closing) End("主机监听已停止。"); }
        }

        private static bool ValidMember(string id, string name)
        {
            Guid value;
            return Guid.TryParseExact(id, "N", out value) && !string.IsNullOrWhiteSpace(name)
                && name.Length <= 64 && !name.Any(char.IsControl);
        }

        private async void ServeGuest(TcpClient socket)
        {
            RoomLink link = null;
            try
            {
                link = new RoomLink(socket, null);
                using (new Timer(delegate { socket.Close(); }, null, 7000, Timeout.Infinite))
                {
                    await link.Stream.AuthenticateAsServerAsync(certificate, false, SslProtocols.Tls12, false);
                    var hello = await link.Receive();
                    if (closing || hello.Kind != "join4" || hello.Room != RoomId || hello.Secret != invite.Secret ||
                        !ValidMember(hello.Id, hello.Name) || hello.Id == SelfId || guests.ContainsKey(hello.Id))
                    {
                        await link.Send(new RoomMessage { Kind="reject", Error="邀请已失效或设备已在组内。" });
                        return;
                    }
                    if (guests.Count + 1 >= roomCapacity)
                    {
                        await link.Send(new RoomMessage { Kind="reject", Error="full" });
                        return;
                    }
                    link.Id = hello.Id; link.Name = hello.Name;
                    guests.Add(link.Id, link);
                    handshakes.Remove(socket);
                    UpdateRoster();
                }
                while (!closing && !link.Closed)
                {
                    var msg = await link.Receive();
                    if (closing || link.Removed || msg.Kind == "leave") break;
                    HandleGuest(link, msg);
                }
            }
            catch (Exception) { }
            finally
            {
                handshakes.Remove(socket);
                RoomLink current;
                if (link != null && link.Id != null && guests.TryGetValue(link.Id, out current) && current == link)
                {
                    guests.Remove(link.Id);
                    if (!closing) UpdateRoster();
                }
                if (link != null) link.Dispose(); else socket.Close();
            }
        }

        internal async Task Kick(string memberId)
        {
            RoomLink guest;
            if (!Online || !guests.TryGetValue(memberId, out guest)) return;
            guest.Removed = true;
            guests.Remove(memberId);
            UpdateRoster();
            try { await guest.Send(new RoomMessage { Kind="end", Error="removed" }); }
            catch (Exception) { }
            finally { guest.Dispose(); }
        }

        private void UpdateRoster()
        {
            Members = new[] { new RoomMember { Id=SelfId, Name=Environment.MachineName } }.Concat(
                guests.Values.OrderBy(x => x.Name).ThenBy(x => x.Id).Select(x => new RoomMember { Id=x.Id, Name=x.Name })).ToArray();
            var roster = new RoomMessage { Kind="count", Count=Members.Length };
            foreach (var guest in guests.Values.ToArray()) guest.Post(roster);
            NotifyChanged();
        }

        private void CloseConnections()
        {
            if (listener != null) listener.Stop();
            foreach (var guest in Links) guest.Dispose();
            guests.Clear();
            if (certificate != null) certificate.Dispose();
            Members = new RoomMember[0];
        }
    }
}
#endif
