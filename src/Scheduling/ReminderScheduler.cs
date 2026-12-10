using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace LanBell
{
    internal static class ReminderScheduler
    {
        internal static void Recover(IEnumerable<Reminder> jobs)
        {
            foreach (var job in jobs.Where(item => item.State == "发送中"))
                job.State = "上次发送中断，请核对记录";
        }

        internal static async Task DispatchDue(Profile profile, Func<Network> currentNetwork,
            Func<bool> isBusy, Func<Reminder, Task<string>> deliver, Action changed)
        {
            var due = profile.Data.Jobs.Where(job => job.State == "待发送" && job.DueUtc <= DateTime.UtcNow.Ticks)
                .OrderBy(job => job.DueUtc).ToList();
            foreach (var job in due)
            {
                if (isBusy()) break;
                if (!profile.Data.Jobs.Contains(job)) continue;
                var network = currentNetwork();
                if (network == null) break;
                if (DateTime.UtcNow.Ticks - job.DueUtc > TimeSpan.FromMinutes(1).Ticks)
                    job.State = "已错过";
                else if (job.Mode != network.Mode)
                    job.State = "未发送 · 运行模式不符";
                else
                {
                    job.State = "发送中";
                    try { profile.Save(); }
                    catch { job.State = "待发送"; throw; }
                    changed();
                    try { job.State = await deliver(job); }
                    catch (Exception ex) { job.State = "发送失败 · " + ex.Message; }
                }
                profile.Save();
                changed();
            }
        }
    }
}
