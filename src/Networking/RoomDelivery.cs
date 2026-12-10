using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace LanBell
{
    internal sealed partial class Network
    {
        private sealed class PendingDelivery
        {
            internal readonly HashSet<string> Expected = new HashSet<string>();
            internal readonly HashSet<string> Confirmed = new HashSet<string>();
            internal readonly TaskCompletionSource<bool> Complete = new TaskCompletionSource<bool>();
            internal void Ack(string id)
            {
                if (Expected.Contains(id) && Confirmed.Add(id) && Confirmed.Count == Expected.Count)
                    Complete.TrySetResult(true);
            }
        }

        private readonly Dictionary<string, PendingDelivery> deliveries = new Dictionary<string, PendingDelivery>();
        private readonly Dictionary<string,long> lastSend = new Dictionary<string,long>();
        private readonly Queue<string> receivedTokens = new Queue<string>();
        private TaskCompletionSource<RoomMessage> guestRequest;
        private string requestToken;

        private void HandleGuest(RoomLink link, RoomMessage msg)
        {
            if (msg.Kind == "ping") return;
            if (msg.Kind == "rename" && ValidMember(link.Id, msg.Name))
            {
                link.Name = msg.Name; UpdateRoster(); return;
            }
            Guid id;
            if (!Guid.TryParseExact(msg.Token, "N", out id)) throw new InvalidDataException();
            if (msg.Kind == "ack")
            {
                PendingDelivery delivery;
                if (deliveries.TryGetValue(msg.Token, out delivery)) delivery.Ack(link.Id);
                return;
            }
            if (msg.Kind != "send" || !CareMessages.Contains(msg.Body)) throw new InvalidDataException();
            ReplyToSender(link, msg);
        }

        private async void ReplyToSender(RoomLink origin, RoomMessage request)
        {
            try
            {
                var report = await Distribute(origin.Id, origin.Name, request.Body);
                report.Token = request.Token;
                if (!closing && !origin.Closed) await origin.Send(report);
            }
            catch (Exception) { origin.Dispose(); }
        }

        private void HandleHost(RoomMessage msg)
        {
            if (msg.Kind == "ping") return;
            if (msg.Kind == "report")
            {
                if (guestRequest != null && msg.Token == requestToken) guestRequest.TrySetResult(msg);
                return;
            }
            Guid token;
            if (msg.Kind != "note" || !Guid.TryParseExact(msg.Token,"N",out token) ||
                !ValidMember(msg.Id,msg.Name) || !CareMessages.Contains(msg.Body) || msg.Id == SelfId ||
                msg.Time <= 0 || msg.Time > DateTime.MaxValue.Ticks) throw new InvalidDataException();
            if (!receivedTokens.Contains(msg.Token))
            {
                Received(msg.Id, msg.Name, msg.Body, msg.Time);
                receivedTokens.Enqueue(msg.Token);
                if (receivedTokens.Count > 256) receivedTokens.Dequeue();
            }
            upstream.Post(new RoomMessage { Kind="ack", Token=msg.Token });
        }

        internal async Task<RoomMessage> SendReminder(string body)
        {
            if (!Online || !CareMessages.Contains(body)) throw new IOException("当前无法发送。");
            if (State == RoomState.Hosting) return await Distribute(SelfId, profile.Data.Name, body);
            if (guestRequest != null) throw new IOException("上一条提醒正在等待回执。");
            var waiting = new TaskCompletionSource<RoomMessage>();
            guestRequest = waiting;
            requestToken = Guid.NewGuid().ToString("N");
            try
            {
                await upstream.Send(new RoomMessage { Kind="send", Body=body, Token=requestToken });
                if (await Task.WhenAny(waiting.Task, Task.Delay(10000)) != waiting.Task)
                    throw new IOException("等待主机回执超时。");
                var result = await waiting.Task;
                if (result == null) throw new IOException("与主机的连接已断开，送达情况未知。");
                return result;
            }
            finally { if (guestRequest == waiting) guestRequest = null; }
        }

        private async Task<RoomMessage> Distribute(string sender, string name, string body)
        {
            long now = clock.ElapsedMilliseconds;
            foreach (var old in lastSend.Where(p => now-p.Value >= 3000).Select(p => p.Key).ToArray()) lastSend.Remove(old);
            if (lastSend.ContainsKey(sender))
                return new RoomMessage { Kind="report", Error="请间隔 3 秒再发送。" };
            lastSend[sender] = now;
            var targets = Members.Where(m => m.Id != sender).ToArray();
            var delivery = new PendingDelivery();
            foreach (var target in targets) delivery.Expected.Add(target.Id);
            var note = new RoomMessage { Kind="note", Token=Guid.NewGuid().ToString("N"), Id=sender, Name=name,
                Body=body, Time=DateTime.UtcNow.Ticks };
            if (targets.Length > 0) { LastSender=sender; LastTime=note.Time; }
            deliveries.Add(note.Token, delivery);
            try
            {
                foreach (var guest in guests.Values.Where(l => l.Id != sender).ToArray()) guest.Post(note);
                if (sender != SelfId)
                {
                    Received(sender, name, body, note.Time);
                    delivery.Ack(SelfId);
                }
                if (targets.Length > delivery.Confirmed.Count)
                    await Task.WhenAny(delivery.Complete.Task, Task.Delay(5500));
                return new RoomMessage { Kind="report", Members=targets, Confirmed=delivery.Confirmed.ToArray(), Time=note.Time };
            }
            finally { deliveries.Remove(note.Token); }
        }

        private void FailGuestRequest()
        {
            var pending = guestRequest;
            if (pending != null) pending.TrySetResult(null);
        }
    }
}
