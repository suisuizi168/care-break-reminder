using System.Windows.Forms;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly ListView jobs = new ListView();
        private readonly ContextMenuStrip jobMenu = new ContextMenuStrip();
        private bool ticking;
        private int ticks;

        private void BuildRecords()
        {
            var p = Page("  定时/记录  ", 1);
            FillRow(p); FillRow(p);
            var plans=Grid(1);plans.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Row(plans,39); FillRow(plans);
            p.Controls.Add(Card(plans,new Padding(12,5,12,9),new Padding(0,0,0,5)),0,0);
            var heading = Grid(2);
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            heading.Controls.Add(LabelOf("定时任务", 12, true), 0, 0);
            var plan = ActionButton("定时计划", OpenSchedule);
            heading.Controls.Add(plan, 1, 0);
            plans.Controls.Add(heading, 0, 0);
            InitList(jobs, "计划时间", 148, "接收范围", 142, "状态", 175, "提醒内容", 250);
            jobs.MultiSelect = false;
            jobs.ShowItemToolTips = true;
            var delete = jobMenu.Items.Add("删除计划");
            delete.Click += delegate { RemoveJob(jobMenu.Tag as Reminder); };
            jobs.MouseUp += delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Right) return;
                var item = jobs.GetItemAt(e.X, e.Y);
                if (item == null) return;
                item.Selected = true;
                var job = (Reminder)item.Tag;
                jobMenu.Tag = job; delete.Enabled = job.State != "发送中";
                jobMenu.Show(jobs, e.Location);
            };
            jobs.MouseDoubleClick += delegate(object sender, MouseEventArgs e) {
                var item = jobs.GetItemAt(e.X, e.Y);
                if (e.Button == MouseButtons.Left && item != null) EditSchedule((Reminder)item.Tag);
            };
            plans.Controls.Add(jobs, 0, 1);
            BuildHistory(p);
        }

        private void OpenSchedule()
        {
            EditSchedule(null);
        }

        private void EditSchedule(Reminder job)
        {
            if (job != null && job.State == "发送中") { Info("此计划正在发送，请稍后再编辑。"); return; }
            string originalState = job == null ? null : job.State;
            DateTime? initial = job == null ? (DateTime?)null : new DateTime(job.DueUtc, DateTimeKind.Utc).ToLocalTime();
            using (var dialog = new ScheduleDialog(profile.Data.Joined, initial, due => SavePlan(job, originalState, due)))
                dialog.ShowDialog(this);
        }

        private string SavePlan(Reminder original, string originalState, DateTime due)
        {
            if (!profile.Data.Joined) return "请先加入通知组。";
            var list = profile.Data.Jobs;
            int index = original == null ? list.Count : list.IndexOf(original);
            if (original != null && (index < 0 || original.State != originalState || original.State == "发送中"))
                return "计划状态已改变，请关闭后重新打开。";
            var updated = new Reminder { DueUtc = due.ToUniversalTime().Ticks, Groups = new[] { DeviceGroups.BuiltIn },
                Mode = localTest ? "本机" : "局域网",
                Message = original != null && original.State == "待发送" && CareMessages.Contains(original.Message)
                    ? original.Message : CareMessages.Pick() };
            if (original == null) list.Add(updated);
            else { updated.Id = original.Id; list[index] = updated; }
            try { profile.Save(); }
            catch (Exception ex)
            {
                if (original == null) list.Remove(updated); else list[index] = original;
                return "保存失败 · " + ex.Message;
            }
            PaintJobs();
            status.Text = original == null ? "定时计划已保存。" : "定时计划已更新。";
            return null;
        }

        private Task<string> SendReminder(Reminder job)
        {
            if (job.Groups == null || !job.Groups.Contains(DeviceGroups.BuiltIn)) return Task.FromResult("已停用 · 旧计划");
            return SendBuiltInGroup(true, job.Message);
        }

        private void RemoveJob(Reminder job)
        {
            if (job == null) return;
            if (job.State == "发送中") { Info("请等待发送结束。"); return; }
            var list = profile.Data.Jobs;
            int index = list.IndexOf(job);
            if (index < 0) return;
            list.RemoveAt(index);
            try { profile.Save(); }
            catch (Exception ex) { list.Insert(index, job); Info("任务移除失败 · " + ex.Message); }
            PaintJobs();
        }

        private void PaintJobs()
        {
            jobs.Items.Clear();
            foreach(var j in profile.Data.Jobs.OrderBy(j=>j.DueUtc))
            {
                bool grouped = j.Groups != null && j.Groups.Length > 0;
                string audience = grouped ? string.Join("、", j.Groups) :
                    (j.All ? "全部设备" : string.Join("、", j.Targets.Select(t => t.Name)));
                string time = new DateTime(j.DueUtc, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
                jobs.Items.Add(new ListViewItem(new[] { time, j.Mode + " · " + audience, j.State,
                    j.Message ?? (grouped ? "组名提醒" : "") }) { Tag = j, ToolTipText = j.Message });
            }
        }

        private async void OnTick(object s,EventArgs e)
        {
            UpdateCooldownButtons();
            if (ticking) return;
            if (addressChanged && !busy)
            {
                addressChanged = false;
                EnsureConnectionForRefresh();
            }
            if (net == null) return;
            ticking = true;
            try
            {
                if (!net.Lan && ++ticks % 2 == 0) net.Refresh();
                await ReminderScheduler.DispatchDue(profile, () => net, () => busy,
                    SendReminder, PaintJobs);
            }
            catch(Exception ex) { status.Text="定时检查失败："+ex.Message; }
            finally { ticking=false; }
        }
    }
}
