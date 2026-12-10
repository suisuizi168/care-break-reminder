using System;
using System.Diagnostics;
using System.Linq;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly Stopwatch sendClock=Stopwatch.StartNew();
        private long nextSend;

        private int RemainingSeconds()
        {
            return (int)Math.Max(0,(nextSend-sendClock.ElapsedMilliseconds+999)/1000);
        }

        private async void SendGroup()
        {
            var owner=net;
            if (owner==null || !owner.Online || busy) return;
            const string group=DeviceGroups.BuiltIn;
            int seconds=RemainingSeconds();
            if (seconds>0)
            {
#if HOST
                status.Text="请在 "+seconds+" 秒后再次发送。";
#endif
                return;
            }
            activeDeliveries++;
            try
            {
                nextSend=sendClock.ElapsedMilliseconds+3000;
                UpdateCooldownButtons();
                bool local=profile.Data.NotifyLocal;
                if (local)
#if HOST
                    ReceiveReminder(profile.Data.Id,Environment.MachineName,group,DateTime.UtcNow.Ticks);
#else
                    ReceiveReminder(null,null,group,0);
#endif
#if HOST
                status.Text="正在发送…";
#else
                deliveryReceipt.Text=string.Empty;
#endif
                var report=await owner.SendReminder();
                if (IsDisposed || owner!=net) return;
                if (report.Error!=null)
                {
#if HOST
                    LogDelivery("未发送",Environment.MachineName);
#endif
                    ReportStatus(report.Error); return;
                }
#if HOST
                foreach (var member in report.Members)
                    LogDelivery(report.Confirmed.Contains(member.Id) ? "已送达" : "未确认送达",member.Name);
                if (report.Delivered>0) MarkLastReminder(profile.Data.Id,report.Time);
                if (report.Total==0 && !local) LogDelivery("未发送",Environment.MachineName);
                status.Text=report.Total==0 ? "组内暂无其他成员" : "已送达 "+report.Delivered+"/"+report.Total;
                if (local) status.Text+=" · 本机已接收";
#else
                if (report.Total>0) deliveryReceipt.Text="已送达 "+report.Delivered+"/"+report.Total;
#endif
            }
            catch (Exception ex)
            {
                if (!IsDisposed && owner==net)
                {
                    ReportStatus("未确认送达 · "+ex.GetBaseException().Message);
#if HOST
                    LogDelivery("未确认送达",Environment.MachineName);
#endif
                }
            }
            finally { activeDeliveries--; if (!IsDisposed) UpdateCooldownButtons(); }
        }
    }
}
