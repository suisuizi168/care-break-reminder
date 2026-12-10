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
    internal enum RoomState { Joining, Hosting, Connected, Reconnecting, Ended }

    internal sealed partial class Network : IDisposable
    {
        private readonly Profile profile;
        private readonly bool localTest;
        private readonly Dictionary<string, RoomLink> guests = new Dictionary<string, RoomLink>();
        private readonly HashSet<TcpClient> handshakes = new HashSet<TcpClient>();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private TcpListener listener;
        private X509Certificate2 certificate;
        private RoomLink upstream;
        private bool closing;
        private RoomInvite invite;

        internal RoomState State { get; private set; }
        internal bool Online { get { return !closing && (State == RoomState.Hosting || State == RoomState.Connected); } }
        internal string RoomId { get { return invite == null ? null : invite.Room; } }
        internal string Invitation { get { return State == RoomState.Hosting ? invite.ToString() : null; } }
        internal RoomMember[] Members { get; private set; }
        internal string LastSender { get; private set; }
        internal long LastTime { get; private set; }
        internal Action Changed;
        internal Action<string> Ended;
        internal Action<string,string,string,long> Received;
        private string SelfId { get { return profile.Data.Id; } }

        internal Network(Profile profile, bool localTest)
        {
            this.profile = profile; this.localTest = localTest;
            Members = new RoomMember[0]; State = RoomState.Joining;
        }

        internal async Task Host()
        {
            IPAddress address = localTest ? IPAddress.Loopback : RoomInvite.HostAddress();
            var generated = await Task.Run(() => RoomInvite.CreateCertificate());
            if (closing) { generated.Dispose(); throw new OperationCanceledException(); }
            certificate = generated;
            listener = new TcpListener(address, localTest ? 0 : RoomInvite.Port);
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
                    if (closing || handshakes.Count >= 8 || guests.Count >= 63) { socket.Close(); continue; }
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
                    if (closing || hello.Kind != "join" || hello.Room != RoomId || hello.Secret != invite.Secret ||
                        !ValidMember(hello.Id, hello.Name) || hello.Id == SelfId || guests.ContainsKey(hello.Id) || guests.Count >= 63)
                    {
                        await link.Send(new RoomMessage { Kind="reject", Error="邀请已失效、组已满或设备已在组内。" });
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
                    if (closing || msg.Kind == "leave") break;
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

        private void UpdateRoster()
        {
            Members = new[] { new RoomMember { Id=SelfId, Name=profile.Data.Name } }.Concat(
                guests.Values.OrderBy(x => x.Name).ThenBy(x => x.Id).Select(x => new RoomMember { Id=x.Id, Name=x.Name })).ToArray();
            var roster = new RoomMessage { Kind="roster", Members=Members, Room=RoomId, Id=LastSender, Time=LastTime };
            foreach (var guest in guests.Values.ToArray()) guest.Post(roster);
            NotifyChanged();
        }

        private void ReadRoster(RoomMessage msg)
        {
            if (msg.Kind != "roster" || msg.Room != RoomId || msg.Members == null || msg.Members.Length < 2 ||
                msg.Members.Length > 64 || msg.Members.Any(m => m == null || !ValidMember(m.Id, m.Name)) ||
                msg.Members.Select(m => m.Id).Distinct().Count() != msg.Members.Length ||
                !msg.Members.Any(m => m.Id == SelfId)) throw new InvalidDataException("主机返回了无效的成员列表。");
            Members = msg.Members;
            LastSender = msg.Id;
            LastTime = msg.Time;
        }

        internal async Task Join(string invitation)
        {
            invite = RoomInvite.Parse(invitation, localTest);
            await Connect();
            WatchHost(); Heartbeat();
        }

        private async Task Connect()
        {
            var socket = new TcpClient(AddressFamily.InterNetwork);
            handshakes.Add(socket);
            RoomLink link = null;
            try
            {
                using (new Timer(delegate { socket.Close(); }, null, 5000, Timeout.Infinite))
                {
                    await socket.ConnectAsync(invite.Endpoint.Address, invite.Endpoint.Port);
                    link = new RoomLink(socket, invite.Pin);
                    await link.Stream.AuthenticateAsClientAsync("CareBreakReminder", null, SslProtocols.Tls12, false);
                    await link.Send(new RoomMessage { Kind="join", Id=SelfId, Name=profile.Data.Name, Secret=invite.Secret, Room=RoomId });
                    var roster = await link.Receive();
                    if (roster.Kind == "reject") throw new InvalidDataException("邀请已失效、组已满或设备已在组内。");
                    ReadRoster(roster);
                    if (closing) throw new OperationCanceledException();
                    upstream = link; State = RoomState.Connected;
                    NotifyChanged();
                }
            }
            catch
            {
                if (link != null) link.Dispose(); else socket.Close();
                throw;
            }
            finally { handshakes.Remove(socket); }
        }

        private async void WatchHost()
        {
            while (!closing)
            {
                try
                {
                    while (!closing)
                    {
                        var msg = await upstream.Receive();
                        if (closing) return;
                        if (msg.Kind == "end") { End("主机已解散组。"); return; }
                        if (msg.Kind == "roster") { ReadRoster(msg); NotifyChanged(); }
                        else HandleHost(msg);
                    }
                }
                catch (Exception) { if (closing) return; }
                upstream.Dispose(); upstream = null;
                FailGuestRequest();
                State = RoomState.Reconnecting; NotifyChanged();
                long until = clock.ElapsedMilliseconds + 30000;
                while (!closing && clock.ElapsedMilliseconds + 5000 < until)
                {
                    await Task.Delay(1500);
                    if (closing) return;
                    try { await Connect(); break; }
                    catch (AuthenticationException) { End("原组已失效，请获取新的邀请。"); return; }
                    catch (Exception) { }
                }
                if (!closing && State != RoomState.Connected) { End("与主机断开，重连超时，已退出组。"); return; }
            }
        }

        private async void Heartbeat()
        {
            while (!closing)
            {
                await Task.Delay(8000);
                if (closing) return;
                var links = State == RoomState.Hosting ? guests.Values.ToArray() : new[] { upstream };
                foreach (var link in links.Where(l => l != null && !l.Closed))
                {
                    if (link.Idle.ElapsedMilliseconds > 25000) link.Dispose();
                    else link.Post(new RoomMessage { Kind="ping" });
                }
            }
        }

        private void NotifyChanged() { if (Changed != null) Changed(); }

        internal void Rename()
        {
            if (State == RoomState.Hosting) UpdateRoster();
            else if (Online) upstream.Post(new RoomMessage { Kind="rename", Name=profile.Data.Name });
        }

        internal async Task Leave()
        {
            if (closing) return;
            closing = true;
            var links = State == RoomState.Hosting ? guests.Values.ToArray() : new[] { upstream };
            var farewell = new RoomMessage { Kind=State == RoomState.Hosting ? "end" : "leave" };
            try { await Task.WhenAll(links.Where(l => l != null && !l.Closed).Select(l => l.Send(farewell))); }
            catch (Exception) { }
            finally { Dispose(); }
        }

        private void End(string reason) { Dispose(); if (Ended != null) Ended(reason); }

        public void Dispose()
        {
            closing = true; State = RoomState.Ended;
            if (listener != null) listener.Stop();
            foreach (var s in handshakes.ToArray()) s.Close();
            foreach (var guest in guests.Values.ToArray()) guest.Dispose();
            guests.Clear();
            if (upstream != null) upstream.Dispose();
            if (certificate != null) { certificate.Dispose(); certificate = null; }
            FailGuestRequest(); Members = new RoomMember[0];
        }
    }
}
