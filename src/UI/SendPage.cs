using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private void PaintPeers()
        {
            var online = net == null ? new Peer[0] : net.Peers.Values.OrderBy(p => p.Name).ThenBy(p => p.Id).ToArray();
            PaintDirectory(online);
        }

        private static readonly TimeSpan SendCooldown = TimeSpan.FromSeconds(3);
        private readonly Stopwatch sendClock = Stopwatch.StartNew();
        private readonly Dictionary<string, long> nextGroupSend = new Dictionary<string, long>(DeviceGroups.Comparer);

        private int RemainingSeconds(string group)
        {
            long until;
            if (!nextGroupSend.TryGetValue(group, out until)) return 0;
            long remaining = until - sendClock.ElapsedMilliseconds;
            if (remaining > 0) return (int)((remaining + 999) / 1000);
            nextGroupSend.Remove(group);
            return 0;
        }

        private async void SendGroup(string group)
        {
            if (!profile.Data.Memberships.Contains(group, GroupNames)) return;
            int seconds = RemainingSeconds(group);
            if (seconds > 0) { status.Text = "「" + group + "」可在 " + seconds + " 秒后再次发送。"; return; }
            await SendBuiltInGroup(false, CareMessages.Pick());
        }

        private Task<string> SendBuiltInGroup(bool scheduled, string message)
        {
            const string group = DeviceGroups.BuiltIn;
            return RunDelivery(async network =>
            {
                int seconds;
                while (scheduled && (seconds = RemainingSeconds(group)) > 0)
                {
                    await Task.Delay(seconds * 1000);
                    if (net != network || IsDisposed || Disposing) return "未发送 · 连接已更改";
                }
                if (!profile.Data.Joined) return "未发送 · 本机未加入该组";
                nextGroupSend[group] = sendClock.ElapsedMilliseconds + (long)SendCooldown.TotalMilliseconds;
                UpdateCooldownButtons();
                bool local = profile.Data.NotifyLocal;
                long sentUtc = DateTime.UtcNow.Ticks;
                if (local) ReceiveReminder(profile.Data.Id, "本机", message, group, sentUtc);
                var targets = network == null ? new List<Target>() : network.Peers.Values
                    .Where(network.IsCurrentMember)
                    .Select(peer => new Target { Id = peer.Id, Name = peer.Name }).ToList();
                if (targets.Count == 0)
                {
                    string reason = network == null ? "网卡未连接" : "组内暂无其他已登记成员";
                    if (!local) LogDelivery("未发送", group + " · " + reason, message);
                    return local ? reason + " · 本机已接收" : "未发送 · " + reason;
                }
                var failures = await SendToTargets(network, targets, message, group, sentUtc);
                return Receipt(targets.Count, failures) + (local ? " · 本机已接收" : "");
            }, profile.Data.NotifyLocal, message);
        }

        private async Task<string[]> SendToTargets(Network network, List<Target> targets, string body, string group, long sentUtc)
        {
            var results = await Task.WhenAll(targets.Select(async target =>
            {
                Peer peer;
                string reason = network.Peers.TryGetValue(target.Id, out peer)
                    ? await network.Send(peer, body, group, sentUtc) : "设备登记已变更";
                if (reason == null)
                {
                    MarkLastReminder(profile.Data.Id, sentUtc);
                    LogDelivery("已送达", target.Name, body);
                    return null;
                }
                string endpoint = peer == null ? target.Name : peer.Address + ":" + peer.Port;
                string detail = endpoint + " · " + reason;
                LogDelivery("未确认送达", target.Name + " · " + detail, body);
                return detail;
            }));
            return results.Where(reason => reason != null).ToArray();
        }

        private static string Receipt(int attempted, IList<string> failures)
        {
            string count = "已送达 " + (attempted - failures.Count) + " / " + attempted;
            return failures.Count == 0 ? count : count + " · " + failures[0];
        }

        private async Task<string> RunDelivery(Func<Network, Task<string>> action, bool allowLocalOnly, string message)
        {
            if (net == null && !localTest) EnsureConnectionForRefresh();
            var owner = net;
            if (owner == null && !allowLocalOnly)
            {
                LogDelivery("未发送", "网卡 · " + directoryFeedback.Text, message);
                return status.Text = "未发送 · " + directoryFeedback.Text;
            }

            activeDeliveries++;
            adapters.Enabled = directoryRefresh.Enabled = false;
            try
            {
                if (owner != null && !owner.Lan) owner.Refresh();
                status.Text = "正在发送…";
                string result = await action(owner);
                if (!IsDisposed && !Disposing && owner == net)
                {
                    status.Text = result;
                    if (owner != null) BeginInvoke((Action)delegate {
                        if (profile.Data.Joined) RefreshDirectoryView(owner);
                    });
                }
                return result;
            }
            finally
            {
                activeDeliveries--;
                if (!busy && !IsDisposed && !Disposing)
                {
                    adapters.Enabled = true;
                    directoryRefresh.Enabled = refreshingNetwork == null;
                }
            }
        }
    }
}
