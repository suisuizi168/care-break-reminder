#if !HOST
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
    internal sealed class RoomFullException : IOException
    {
        internal const string Notice = "该组人数已满";
        internal RoomFullException() : base(Notice) { }
    }

    internal sealed partial class Network
    {
        private RoomLink upstream;
        internal bool InvitationExpired { get; private set; }
        internal int OnlineCount { get; private set; }
        private RoomLink[] Links { get { return new[] { upstream }; } }
        private const string Farewell = "leave";
        internal const string RemovedNotice = "连接超时";

        private void ReadCount(RoomMessage message)
        {
            if (message.Kind != "count" || message.Count < 2 || message.Count > 64)
                throw new InvalidDataException("主机返回了无效的在线人数。");
            OnlineCount = message.Count;
        }

        internal async Task Join(string invitation)
        {
            invite = RoomInvite.Parse(invitation);
            await Connect();
            WatchHost(); Heartbeat();
        }

        private async Task Connect()
        {
            InvitationExpired = false;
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
                    await link.Send(new RoomMessage { Kind="join4", Id=SelfId, Name=Environment.MachineName, Secret=invite.Secret, Room=RoomId });
                    var reply = await link.Receive();
                    if (reply.Kind == "reject" && reply.Error == "full") throw new RoomFullException();
                    if (reply.Kind == "reject") throw new InvalidDataException("邀请已失效、组已满或设备已在组内。");
                    ReadCount(reply);
                    if (closing) throw new OperationCanceledException();
                    upstream = link; State = RoomState.Connected;
                    NotifyChanged();
                }
            }
            catch (Exception ex)
            {
                var socketError = ex.GetBaseException() as SocketException;
                InvitationExpired = ex is AuthenticationException ||
                    (socketError != null && socketError.SocketErrorCode == SocketError.ConnectionRefused);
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
                        if (msg.Kind == "end")
                        {
                            InvitationExpired = msg.Error != "removed";
                            End(InvitationExpired ? "主机已解散组。" : RemovedNotice);
                            return;
                        }
                        if (msg.Kind == "count") { ReadCount(msg); NotifyChanged(); }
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
                    catch (RoomFullException) { End(RoomFullException.Notice); return; }
                    catch (AuthenticationException) { End("原组已失效，请获取新的邀请。"); return; }
                    catch (Exception) { }
                }
                if (!closing && State != RoomState.Connected) { End("与主机断开，重连超时，已退出组。"); return; }
            }
        }

        private void CloseConnections()
        {
            if (upstream != null) upstream.Dispose();
            FailGuestRequest();
            OnlineCount = 0;
        }
    }
}
#endif
