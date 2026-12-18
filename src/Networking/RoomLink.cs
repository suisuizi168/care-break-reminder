using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LanBell
{
#if HOST
    internal sealed class RoomMember
    {
        public string Id, Name;
    }

#endif

    internal sealed class RoomMessage
    {
        public string Kind { get; set; }
        public string Room { get; set; }
        public string Secret { get; set; }
        public string Id { get; set; }
        public string Name { get; set; }
        public string Token { get; set; }
        public string Error { get; set; }
        public int Count { get; set; }
        public int Total { get; set; }
        public int Delivered { get; set; }
#if HOST
        internal long Time;
        internal RoomMember[] Members;
        internal string[] Confirmed;
#endif

        internal object WireData()
        {
            switch (Kind)
            {
                case "join4": return new { Kind, Room, Secret, Id, Name };
                case "count": return new { Kind, Count };
                case "send": case "note": return new { Kind, Token };
                case "ack": return new { Kind, Token };
                case "report": return new { Kind, Token, Total, Delivered, Error };
                case "reject": return new { Kind, Error };
                case "end": return new { Kind, Error };
                case "ping": case "leave": return new { Kind };
                default: throw new InvalidDataException("未知的组消息。");
            }
        }
    }

    internal sealed class RoomLink : IDisposable
    {
        private readonly TcpClient client;
        private readonly SemaphoreSlim writes = new SemaphoreSlim(1);
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 32768, RecursionLimit = 8 };
        internal readonly SslStream Stream;
        internal readonly Stopwatch Idle = Stopwatch.StartNew();
#if HOST
        internal string Id, Name;
        internal bool Removed;
#endif
        internal bool Closed { get; private set; }

        internal RoomLink(TcpClient socket, string pin)
        {
            client = socket; client.NoDelay = true;
            Stream = pin == null ? new SslStream(client.GetStream(), false) :
                new SslStream(client.GetStream(), false, (sender, cert, chain, errors) =>
                    cert != null && RoomInvite.Fingerprint(cert) == pin);
        }

        internal async Task Send(RoomMessage message)
        {
            byte[] body = Encoding.UTF8.GetBytes(json.Serialize(message.WireData()));
            if (body.Length > 32768) throw new InvalidDataException("组消息过长。");
            var frame = new byte[body.Length + 4];
            Buffer.BlockCopy(BitConverter.GetBytes(IPAddress.HostToNetworkOrder(body.Length)), 0, frame, 0, 4);
            Buffer.BlockCopy(body, 0, frame, 4, body.Length);
            if (!await writes.WaitAsync(4000)) { Dispose(); throw new IOException("连接写入超时。"); }
            try
            {
                using (new Timer(delegate { client.Close(); }, null, 4000, Timeout.Infinite))
                    await Stream.WriteAsync(frame, 0, frame.Length);
            }
            catch { Dispose(); throw; }
            finally { writes.Release(); }
        }

        private async Task<byte[]> Read(int length)
        {
            var bytes = new byte[length];
            for (int pos = 0; pos < length;)
            {
                int count = await Stream.ReadAsync(bytes, pos, length - pos);
                if (count == 0) throw new EndOfStreamException();
                pos += count;
            }
            return bytes;
        }

        internal async Task<RoomMessage> Receive()
        {
            int size = IPAddress.NetworkToHostOrder(BitConverter.ToInt32(await Read(4), 0));
            if (size <= 0 || size > 32768) throw new InvalidDataException("组消息长度无效。");
            var message = json.Deserialize<RoomMessage>(Encoding.UTF8.GetString(await Read(size)));
            if (message == null || message.Kind == null) throw new InvalidDataException("组消息无效。");
            Idle.Restart();
            return message;
        }

        internal async void Post(RoomMessage message)
        {
            try { await Send(message); }
            catch (Exception) { Dispose(); }
        }

        public void Dispose()
        {
            if (Closed) return;
            Closed = true;
            client.Close();
            Stream.Dispose();
        }
    }
}
