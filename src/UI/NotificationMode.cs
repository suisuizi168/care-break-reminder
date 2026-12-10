using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly List<ToolStripMenuItem> modeItems = new List<ToolStripMenuItem>();

        private void AddDutyMenu(ContextMenuStrip menu)
        {
            menu.Items.Add(new ToolStripSeparator());
            AddModeOptions(menu.Items);
            menu.Items.Add(new ToolStripSeparator());
        }

        private void AddModeOptions(ToolStripItemCollection items)
        {
            foreach (bool quiet in new[] { false, true })
            {
                var item = new ToolStripMenuItem(quiet ? "勿扰" : "启用") { Tag = quiet };
                item.Click += delegate { SetQuiet(quiet); };
                modeItems.Add(item);
                items.Add(item);
            }
            SyncMode();
        }

        private void SetQuiet(bool quiet)
        {
            bool previous = profile.Data.DoNotDisturb;
            if (previous == quiet) return;
            profile.Data.DoNotDisturb = quiet;
            try { profile.Save(); }
            catch (Exception ex)
            {
                profile.Data.DoNotDisturb = previous;
                Info("模式保存失败 · " + ex.Message);
            }
            SyncMode();
        }

        private void SyncMode()
        {
            bool quiet = profile.Data.DoNotDisturb;
            foreach (var item in modeItems) item.Checked = (bool)item.Tag == quiet;
        }

        private async void ReceiveReminder(string senderId, string sender, string group, long sentUtc)
        {
            if (group != DeviceGroups.BuiltIn || !profile.Data.Joined) return;
#if HOST
            MarkLastReminder(senderId, sentUtc);
            LogDelivery("收到", sender);
#endif
            if (profile.Data.DoNotDisturb) return;
            var rule = profile.Data.DefaultReceiveRule;
            long now = DateTime.UtcNow.Ticks;
            if (rule.SilenceMinutes > 0)
            {
                long last = profile.Data.LastAlertUtcTicks;
                if (last > 0 && last <= now && now - last < TimeSpan.FromMinutes(rule.SilenceMinutes).Ticks) return;
                profile.Data.LastAlertUtcTicks = now;
                try { profile.Save(); }
                catch (Exception ex) { ReportStatus("静默状态保存失败 · " + ex.Message); }
            }
            if (rule.OpensWindow)
            {
                try
                {
                    await windowLauncher.Open(rule);
                    return;
                }
                catch (Exception ex)
                {
                    if (IsDisposed || Disposing) return;
                    ReportStatus("启动失败 · " + ex.Message);
                    if (profile.Data.DoNotDisturb) return;
                }
            }
            ShowReminderBalloon();
        }

        private void ShowReminderBalloon()
        {
#if !HOST
            if (supportsGuestToasts)
            {
                try { PrepareGuestNotifications(); GuestNotificationSender.Show(); }
                catch (Exception ex) { ReportStatus("通知失败 · " + ex.Message); }
                return;
            }
#endif
            tray.BalloonTipTitle = string.Empty;
            tray.BalloonTipText = Program.DisplayName;
            tray.BalloonTipIcon = ToolTipIcon.Info;
            tray.ShowBalloonTip(5000);
        }
    }
}
