#if !HOST
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace LanBell
{
    internal sealed partial class Network
    {
        private readonly Queue<string> receivedTokens = new Queue<string>();
        private TaskCompletionSource<RoomMessage> guestRequest;
        private string requestToken;

        private void HandleHost(RoomMessage msg)
        {
            if (msg.Kind == "ping") return;
            if (msg.Kind == "report")
            {
                if (msg.Error == null && (msg.Total < 0 || msg.Total > 63 || msg.Delivered < 0 || msg.Delivered > msg.Total))
                    throw new InvalidDataException("送达回执无效。");
                if (guestRequest != null && msg.Token == requestToken) guestRequest.TrySetResult(msg);
                return;
            }
            Guid token;
            if (msg.Kind != "note" || !Guid.TryParseExact(msg.Token,"N",out token)) throw new InvalidDataException();
            if (!receivedTokens.Contains(msg.Token))
            {
                Received(null, null, 0);
                receivedTokens.Enqueue(msg.Token);
                if (receivedTokens.Count > 256) receivedTokens.Dequeue();
            }
            upstream.Post(new RoomMessage { Kind="ack", Token=msg.Token });
        }

        internal async Task<RoomMessage> SendReminder()
        {
            if (!Online) throw new IOException("当前无法发送。");
            if (guestRequest != null) throw new IOException("上一条提醒正在等待回执。");
            var waiting = new TaskCompletionSource<RoomMessage>();
            guestRequest = waiting;
            requestToken = Guid.NewGuid().ToString("N");
            try
            {
                await upstream.Send(new RoomMessage { Kind="send", Token=requestToken });
                if (await Task.WhenAny(waiting.Task, Task.Delay(10000)) != waiting.Task)
                    throw new IOException("等待主机回执超时。");
                var result = await waiting.Task;
                if (result == null) throw new IOException("与主机的连接已断开，送达情况未知。");
                return result;
            }
            finally { if (guestRequest == waiting) guestRequest = null; }
        }

        private void FailGuestRequest()
        {
            var pending = guestRequest;
            if (pending != null) pending.TrySetResult(null);
        }
    }
}
#endif
