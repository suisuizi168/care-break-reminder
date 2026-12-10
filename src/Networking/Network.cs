using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Web.Script.Serialization;

namespace LanBell
{
    internal sealed partial class Network : IDisposable
    {
        internal const int DiscoveryPort = 43671, MessagePort = 43672;
        private readonly Profile profile;
        private readonly Adapter adapter;
        private readonly PacketCodec codec;
        private TcpListener listener;
        private int localPort;
        private UdpClient udp;
        private UdpClient outgoing;
        private FileStream marker;
        private volatile bool stopped;
        private readonly SemaphoreSlim slots = new SemaphoreSlim(12);
        private readonly Dictionary<string,long> seen = new Dictionary<string,long>();
        internal readonly ConcurrentDictionary<string,Peer> Peers = new ConcurrentDictionary<string,Peer>();
        internal Action Changed;
        internal Action<Packet,string> Received;
        internal Action<string> Error;
        internal bool Lan { get { return adapter != null; } }
        internal string Mode { get { return Lan ? "局域网" : "本机"; } }

        internal Network(Profile profile, Adapter adapter)
        {
            this.profile=profile; this.adapter=adapter;
            codec = new PacketCodec(localTest: !Lan);
        }

        internal void Start()
        {
            listener=new TcpListener(Lan ? adapter.Address : IPAddress.Loopback, Lan ? MessagePort : 0);
            listener.Start(16);
            localPort=((IPEndPoint)listener.LocalEndpoint).Port;
            if (Lan)
            {
                udp = new UdpClient(AddressFamily.InterNetwork);
                udp.ExclusiveAddressUse = true;
                udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.PacketInformation, true);
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                outgoing = new UdpClient(new IPEndPoint(adapter.Address, 0));
                outgoing.EnableBroadcast = true;
                if (adapter.InterfaceIndex > 0)
                {
                    const SocketOptionName ipUnicastInterface = (SocketOptionName)31;
                    int index = IPAddress.HostToNetworkOrder(adapter.InterfaceIndex);
                    outgoing.Client.SetSocketOption(SocketOptionLevel.IP, ipUnicastInterface, index);
                    udp.Client.SetSocketOption(SocketOptionLevel.IP, ipUnicastInterface, index);
                }
                RestoreDirectory();
                var socket = udp.Client;
                var receiver = new Thread(() => ListenDiscovery(socket)) { IsBackground = true };
                receiver.Start();
                ListenForReplies();
            }
            else
            {
                string path=Path.Combine(profile.Folder,"online.json");
                var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(Self()));
                marker=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.Read | FileShare.Delete,4096,FileOptions.DeleteOnClose);
                marker.Write(bytes,0,bytes.Length); marker.Flush();
            }
            Accept();
            if (Lan)
            {
                directoryStarted = true;
                if (profile.Data.Joined) AnnounceMembership();
            }
            else Refresh();
        }

        private Peer Self()
        {
            return new Peer { Id=profile.Data.Id, Name=profile.Data.Name, Address=IPAddress.Loopback.ToString(),
                Port=localPort };
        }

        private long lastPacketTime;
        private Packet NewPacket(string kind)
        {
            lock (directoryLock)
            {
                lastPacketTime = Math.Max(lastPacketTime + 1, DateTime.UtcNow.Ticks);
                return new Packet { Kind=kind, ReplyToSource=kind=="find", Id=profile.Data.Id, Name=profile.Data.Name, Token=Guid.NewGuid().ToString("N"),
                Memberships=(kind=="find" || kind=="here") ? profile.Data.Memberships : null, Port=localPort, Time=lastPacketTime };
            }
        }

        public void Dispose()
        {
            lock (directoryLock)
            {
                if (stopped) return;
                if (directoryStarted)
                {
                    try { SaveDirectory(); }
                    catch (Exception ex) { if (Error != null) Error("设备登记保存失败 · " + ex.Message); }
                    try
                    {
                        if (profile.Data.Joined) BroadcastStatus("bye");
                        else SendToContacts("bye");
                    }
                    catch (SocketException ex) { if (Error != null) Error("下线通告失败 · " + ex.Message); }
                }
                stopped = true;
            }
            if(udp!=null) udp.Close();
            if(outgoing!=null) outgoing.Close();
            if(listener!=null) listener.Stop();
            if(marker!=null) marker.Dispose();
        }
    }
}
