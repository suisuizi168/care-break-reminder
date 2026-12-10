using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Xml;
using System.Web.Script.Serialization;

namespace LanBell
{
    internal sealed partial class Network
    {
        private IPEndPoint DiscoveryEndpoint(IPAddress address)
        {
            return new IPEndPoint(address, ((IPEndPoint)udp.Client.LocalEndPoint).Port);
        }

        internal void Refresh()
        {
            if (Lan)
            {
                if(outgoing == null) throw new InvalidOperationException("广播发现未开启");
                var request = NewPacket("find");
                request.ConfirmDiscovery = true;
                var bytes = codec.Encode(request);
                outgoing.Send(bytes, bytes.Length, DiscoveryEndpoint(adapter.Broadcast));
            }
            else
            {
                var found=new HashSet<string>();
                foreach (var slot in new[]{"main","second"})
                {
                    try
                    {
                        using (var file=new FileStream(Path.Combine(profile.Root,slot,"online.json"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                        using (var reader=new StreamReader(file))
                        {
                            var p=new JavaScriptSerializer().Deserialize<Peer>(reader.ReadToEnd());
                            if (p==null || p.Id==profile.Data.Id || p.Address!="127.0.0.1") continue;
                            var settings = Path.Combine(profile.Root, slot, "settings.xml");
                            using (var saved = new FileStream(settings, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                            using (var xml = XmlReader.Create(saved))
                            {
                                var document = new XmlDocument { XmlResolver = null };
                                document.Load(xml);
                                var name = document.SelectSingleNode("/Preferences/Name");
                                if (name != null) p.Name = name.InnerText;
                                var names = document.SelectNodes("/Preferences/Memberships/string | /Preferences/Membership")
                                    .Cast<XmlNode>().Select(node => node.InnerText);
                                p.Memberships = DeviceGroups.Normalize(names);
                            }
                            found.Add(p.Id); Peers[p.Id]=p;
                        }
                    }
                    catch (IOException) { }
                    catch (ArgumentException) { }
                    catch (XmlException) { }
                }
                foreach(var id in Peers.Keys.Where(id=>!found.Contains(id))) { Peer old; Peers.TryRemove(id,out old); }
                if (Changed!=null) Changed();
            }
        }

        private Task directoryRefreshTask;

        internal Task RefreshDirectory(bool announceJoin = false)
        {
            if (!Lan)
            {
                Refresh();
                return Task.FromResult(0);
            }
            if (announceJoin || directoryRefreshTask == null || directoryRefreshTask.IsCompleted)
            {
                Refresh();
                directoryRefreshTask = Task.Delay(1500);
            }
            return directoryRefreshTask;
        }

        private void ListenDiscovery(Socket socket)
        {
            var buffer = new byte[65536];
            while (!stopped)
            {
                try
                {
                    EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    var flags = SocketFlags.None;
                    IPPacketInformation route;
                    int count = socket.ReceiveMessageFrom(buffer, 0, buffer.Length, ref flags, ref remote, out route);
                    if (stopped || count > PacketCodec.MaxFrame || route.Interface != adapter.InterfaceIndex) continue;
                    var packet = new byte[count];
                    Buffer.BlockCopy(buffer, 0, packet, 0, count);
                    OnDiscovery(packet, (IPEndPoint)remote);
                }
                catch (ObjectDisposedException) { return; }
                catch (SocketException ex)
                {
                    if (stopped) return;
                    if (Error != null) Error(ex.Message);
                    System.Threading.Thread.Sleep(250);
                }
            }
        }

        private async void ListenForReplies()
        {
            while (!stopped)
            {
                try
                {
                    var reply = await outgoing.ReceiveAsync().ConfigureAwait(false);
                    if (!stopped) OnDiscovery(reply.Buffer, reply.RemoteEndPoint);
                    continue;
                }
                catch (ObjectDisposedException) { return; }
                catch (SocketException ex)
                {
                    if (stopped) return;
                    if (Error != null) Error(ex.Message);
                }
                await Task.Delay(250).ConfigureAwait(false);
            }
        }

        private readonly Dictionary<string, string> pendingReplies = new Dictionary<string, string>();
        private bool announcementScheduled;

        private async void SendUnconfirmedAnnouncement()
        {
            announcementScheduled = true;
            await Task.Delay(900).ConfigureAwait(false);
            lock (directoryLock)
            {
                announcementScheduled = false;
                if (stopped || pendingReplies.Count == 0) return;
                pendingReplies.Clear();
                try
                {
                    var bytes = codec.Encode(NewPacket("here"));
                    outgoing.Send(bytes, bytes.Length, DiscoveryEndpoint(adapter.Broadcast));
                }
                catch (SocketException ex)
                {
                    if (Error != null) Error("设备通告失败 · " + ex.Message);
                }
            }
        }

        private void OnDiscovery(byte[] bytes, IPEndPoint remote)
        {
            if (bytes.Length > PacketCodec.MaxFrame || !adapter.Contains(remote.Address)) return;
            Packet packet;
            try { packet = codec.Decode(bytes); }
            catch (ArgumentException) { return; }
            catch (InvalidOperationException) { return; }
            if (packet == null || packet.Id == profile.Data.Id || packet.Port != MessagePort) return;
            lock (directoryLock)
            {
                if (stopped) return;
                if (packet.Kind == "seen")
                {
                    string token;
                    if (packet.To == profile.Data.Id && pendingReplies.TryGetValue(packet.Id, out token) &&
                        token == packet.Token) pendingReplies.Remove(packet.Id);
                    return;
                }
                if (packet.Kind != "find" && packet.Kind != "here" && packet.Kind != "bye") return;
                if (packet.Kind == "here" && packet.To != null && packet.To != profile.Data.Id) return;
                if (RecordPresence(packet, remote.Address) && Changed != null) Changed();

                if (packet.Kind == "find")
                {
                    var reply = NewPacket("here");
                    if (packet.ConfirmDiscovery)
                    {
                        reply.To = packet.Id;
                        reply.ConfirmDiscovery = true;
                        pendingReplies[packet.Id] = reply.Token;
                        if (!announcementScheduled) SendUnconfirmedAnnouncement();
                    }
                    var destination = packet.ReplyToSource ? remote : DiscoveryEndpoint(remote.Address);
                    var socket = packet.ConfirmDiscovery ? udp : outgoing;
                    var bytesToSend = codec.Encode(reply);
                    socket.Send(bytesToSend, bytesToSend.Length, destination);
                }
                else if (packet.Kind == "here" && packet.ConfirmDiscovery && packet.To == profile.Data.Id)
                {
                    var confirmation = NewPacket("seen");
                    confirmation.Token = packet.Token;
                    confirmation.To = packet.Id;
                    var ack = codec.Encode(confirmation);
                    outgoing.Send(ack, ack.Length, remote);
                }
            }
        }
    }
}
