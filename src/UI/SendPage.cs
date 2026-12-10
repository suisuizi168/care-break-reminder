using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly Stopwatch sendClock=Stopwatch.StartNew();
        private long nextSend;

        private int RemainingSeconds(string group)
        {
            return (int)Math.Max(0,(nextSend-sendClock.ElapsedMilliseconds+999)/1000);
        }

        private async void SendGroup(string group)
        {
            if (net==null || !net.Online || busy) return;
            await SendBuiltInGroup(false,CareMessages.Pick());
        }

        private async Task<string> SendBuiltInGroup(bool scheduled,string message)
        {
            var owner=net;
            if (owner==null || !owner.Online) return "未发送 · 原组未连接";
            const string group=DeviceGroups.BuiltIn;
            int seconds=RemainingSeconds(group);
            if (!scheduled && seconds>0) return status.Text="请在 "+seconds+" 秒后再次发送。";
            activeDeliveries++;
            try
            {
                if (scheduled && seconds>0) await Task.Delay(seconds*1000);
                if (owner!=net || !owner.Online) return "未发送 · 原组未连接";
                nextSend=sendClock.ElapsedMilliseconds+3000;
                UpdateCooldownButtons();
                bool local=profile.Data.NotifyLocal;
                if (local) ReceiveReminder(profile.Data.Id,"本机",message,group,DateTime.UtcNow.Ticks);
                status.Text="正在发送…";
                var report=await owner.SendReminder(message);
                if (IsDisposed || owner!=net) return "已离开组 · 送达情况未知";
                if (report.Error!=null) { LogDelivery("未发送",group,message); return status.Text=report.Error; }
                if (report.Members==null || report.Confirmed==null) throw new System.IO.InvalidDataException("送达回执无效。");
                foreach (var member in report.Members)
                    LogDelivery(report.Confirmed.Contains(member.Id) ? "已送达" : "未确认送达",member.Name,message);
                if (report.Confirmed.Length>0) MarkLastReminder(profile.Data.Id,report.Time);
                if (report.Members.Length==0 && !local) LogDelivery("未发送","组内暂无其他成员",message);
                return status.Text=(report.Members.Length==0 ? "组内暂无其他成员" :
                    "已送达 "+report.Confirmed.Length+" / "+report.Members.Length)+(local ? " · 本机已接收" : "");
            }
            catch (Exception ex)
            {
                string reason="未确认送达 · "+ex.GetBaseException().Message;
                if (!IsDisposed && owner==net) { status.Text=reason; LogDelivery("未确认送达",group,message); }
                return reason;
            }
            finally { activeDeliveries--; if (!IsDisposed) UpdateCooldownButtons(); }
        }
    }
}
