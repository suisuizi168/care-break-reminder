using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace LanBell
{
    internal sealed partial class Network
    {
        private async void Accept()
        {
            while(!stopped)
            {
                try
                {
                    var client=await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    if(stopped || (Lan && !adapter.Contains(((IPEndPoint)client.Client.RemoteEndPoint).Address)) || !slots.Wait(0))
                    { client.Close(); continue; }
                    ThreadPool.QueueUserWorkItem(delegate { try { Receive(client); } finally { slots.Release(); } });
                }
                catch(ObjectDisposedException) { return; }
                catch(SocketException ex) { if(!stopped && Error!=null) Error(ex.Message); return; }
            }
        }

        private void Receive(TcpClient client)
        {
            using(client)
            try
            {
                client.ReceiveTimeout=3000; client.SendTimeout=3000;
                var stream=client.GetStream(); var p=codec.Decode(PacketCodec.ReadFrame(stream));
                if(stopped || p==null || p.Kind!="note" || p.To!=profile.Data.Id || string.IsNullOrWhiteSpace(p.Body) || p.Body.Length>1000) return;
                if (p.AudienceGroup != DeviceGroups.BuiltIn || p.Body != DeviceGroups.BuiltIn || !profile.Data.Joined) return;
                lock(seen)
                {
                    long cutoff=DateTime.UtcNow.AddMinutes(-10).Ticks;
                    foreach(var id in seen.Where(i=>i.Value<cutoff).Select(i=>i.Key).ToArray()) seen.Remove(id);
                    if(!seen.ContainsKey(p.Token)) { if(Received!=null) Received(p, CareMessages.Contains(p.CareText) ? p.CareText : CareMessages.Pick()); seen[p.Token]=DateTime.UtcNow.Ticks; }
                }
                var ack=NewPacket("ack"); ack.To=p.Id; ack.Token=p.Token; PacketCodec.WriteFrame(stream,codec.Encode(ack));
            }
            catch(Exception ex) { if(!(ex is IOException || ex is InvalidDataException || ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException || ex is ArgumentException)) throw; }
        }

        internal Task<string> Send(Peer peer, string message, string audienceGroup, long sentUtc)
        {
            return Task.Run(delegate
            {
                if (stopped) return "当前连接已关闭";
                var address = IPAddress.Parse(peer.Address);
                if (Lan ? !adapter.Contains(address) : !IPAddress.IsLoopback(address))
                    return "目标不在所选网段";
                var packet = NewPacket("note");
                packet.Time = sentUtc;
                packet.To = peer.Id;
                packet.Body = audienceGroup;
                packet.CareText = message;
                packet.AudienceGroup = audienceGroup;
                return Exchange(address, peer.Port, packet);
            });
        }

        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        private static extern uint GetBestInterface(uint destination, out uint interfaceIndex);

        private static bool ConnectWithTimeout(Socket socket, IPEndPoint destination)
        {
            socket.Blocking = false;
            try
            {
                socket.Connect(destination);
            }
            catch (SocketException ex)
            {
                if (ex.SocketErrorCode != SocketError.WouldBlock) throw;
                var writable = new List<Socket> { socket };
                var failed = new List<Socket> { socket };
                Socket.Select(null, writable, failed, 2500000);
                if (writable.Count == 0 && failed.Count == 0) return false;
                int error = (int)socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error);
                if (error != 0) throw new SocketException(error);
            }
            socket.Blocking = true;
            return true;
        }

        private string Exchange(IPAddress address, int port, Packet packet)
        {
            string stage = "连接";
            try
            {
                if (Lan)
                {
                    uint route;
                    uint result = GetBestInterface(BitConverter.ToUInt32(address.GetAddressBytes(), 0), out route);
                    if (result != 0) return "无法查询目标的 IPv4 路由（" + result + "）";
                    if (route != adapter.InterfaceIndex) return "目标的系统路由与所选网卡不一致";
                }
                using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                {
                    if (!ConnectWithTimeout(socket, new IPEndPoint(address, port))) return "TCP 连接超时";
                    if (stopped) return "当前连接已关闭";
                    stage = "写入通知";
                    socket.ReceiveTimeout = socket.SendTimeout = 3000;
                    using (var stream = new NetworkStream(socket, false))
                    {
                        PacketCodec.WriteFrame(stream, codec.Encode(packet));
                        stage = "等待回执";
                        var ack = codec.Decode(PacketCodec.ReadFrame(stream));
                        if (ack == null || ack.Kind != "ack" || ack.Id != packet.To ||
                            ack.To != packet.Id || ack.Token != packet.Token)
                            return "已连接，回执校验失败";
                        return null;
                    }
                }
            }
            catch (EndOfStreamException) { return "已连接，对端在完整回执前关闭连接"; }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is InvalidDataException || ex is SocketException ||
                    ex is AggregateException || ex is InvalidOperationException || ex is ArgumentException)) throw;
                var socketError = ex.GetBaseException() as SocketException;
                if (socketError == null) return stage + "失败 · " + ex.GetBaseException().Message;
                if (Lan && socketError.SocketErrorCode == SocketError.AddressNotAvailable)
                    return stage + "失败 · Windows 返回地址不可用 (10049)";
                if (socketError.SocketErrorCode == SocketError.TimedOut)
                    return stage == "连接" ? "TCP 连接超时" : stage + "超时";
                if (stage == "连接" && socketError.SocketErrorCode == SocketError.ConnectionRefused)
                    return "TCP 连接被拒绝";
                return stage + "失败 · " + socketError.Message + " (" + socketError.ErrorCode + ")";
            }
        }
    }
}
