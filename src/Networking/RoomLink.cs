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
    internal sealed class RoomMember
    {
        public string Id, Name;
    }

    internal sealed class RoomMessage
    {
        public string Kind, Room, Secret, Id, Name, Token, Body, Error;
        public long Time;
        public RoomMember[] Members;
        public string[] Confirmed;
    }

    internal sealed class RoomLink : IDisposable
    {
        private readonly TcpClient client;
        private readonly SemaphoreSlim writes = new SemaphoreSlim(1);
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 32768, RecursionLimit = 8 };
        internal readonly SslStream Stream;
        internal readonly Stopwatch Idle = Stopwatch.StartNew();
        internal string Id, Name;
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
            byte[] body = Encoding.UTF8.GetBytes(json.Serialize(message));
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
