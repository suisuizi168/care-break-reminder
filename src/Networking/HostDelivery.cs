#if HOST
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
        private void HandleGuest(RoomLink link, RoomMessage msg)
        {
            if (msg.Kind == "ping") return;
            Guid id;
            if (!Guid.TryParseExact(msg.Token, "N", out id)) throw new InvalidDataException();
            if (msg.Kind == "ack")
            {
                PendingDelivery delivery;
                if (deliveries.TryGetValue(msg.Token, out delivery)) delivery.Ack(link.Id);
                return;
            }
            if (msg.Kind != "send") throw new InvalidDataException();
            ReplyToSender(link, msg);
        }

        private async void ReplyToSender(RoomLink origin, RoomMessage request)
        {
            try
            {
                var report = await Distribute(origin.Id, origin.Name);
                report.Token = request.Token;
                if (!closing && !origin.Closed) await origin.Send(report);
            }
            catch (Exception) { origin.Dispose(); }
        }

        internal Task<RoomMessage> SendReminder()
        {
            if (!Online) throw new IOException("当前无法发送。");
            return Distribute(SelfId, Environment.MachineName);
        }

        private async Task<RoomMessage> Distribute(string sender, string name)
        {
            long now = clock.ElapsedMilliseconds;
            foreach (var old in lastSend.Where(p => now-p.Value >= 3000).Select(p => p.Key).ToArray()) lastSend.Remove(old);
            if (lastSend.ContainsKey(sender))
                return new RoomMessage { Kind="report", Error="请间隔 3 秒再发送。" };
            lastSend[sender] = now;
            var targets = Members.Where(m => m.Id != sender).ToArray();
            var delivery = new PendingDelivery();
            foreach (var target in targets) delivery.Expected.Add(target.Id);
            long sentUtc = DateTime.UtcNow.Ticks;
            var note = new RoomMessage { Kind="note", Token=Guid.NewGuid().ToString("N") };
            if (targets.Length > 0) { LastSender=sender; LastTime=sentUtc; }
            deliveries.Add(note.Token, delivery);
            try
            {
                foreach (var guest in guests.Values.Where(l => l.Id != sender).ToArray()) guest.Post(note);
                if (sender != SelfId)
                {
                    Received(sender, name, sentUtc);
                    delivery.Ack(SelfId);
                }
                if (targets.Length > delivery.Confirmed.Count)
                    await Task.WhenAny(delivery.Complete.Task, Task.Delay(5500));
                return new RoomMessage { Kind="report", Total=targets.Length, Delivered=delivery.Confirmed.Count, Members=targets, Confirmed=delivery.Confirmed.ToArray(), Time=sentUtc };
            }
            finally { deliveries.Remove(note.Token); }
        }
    }
}
#endif
