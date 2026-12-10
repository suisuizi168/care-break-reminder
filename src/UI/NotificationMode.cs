using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly RadioButton enabledMode = new RadioButton(), quietMode = new RadioButton();
        private readonly Label modeCaption = new Label { AutoSize = true, Anchor = AnchorStyles.Right,
            ForeColor = Sage.Muted, Margin = new Padding(8, 0, 9, 0), AccessibleName = "当前接收状态" };
        private readonly List<ToolStripMenuItem> modeItems = new List<ToolStripMenuItem>();

        private Control BuildFooter()
        {
            var footer = Grid(3);
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            footer.Controls.Add(status, 0, 0);
            footer.Controls.Add(BuildFooterTip(), 1, 0);
            var modes = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right,
                Margin = Padding.Empty, Padding = new Padding(1), BackColor = Sage.Line };
            foreach (var button in new[] { enabledMode, quietMode })
            {
                bool quiet = button == quietMode;
                button.Appearance = Appearance.Button;
                button.AutoCheck = false;
                button.AutoSize = true;
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 0;
                button.UseVisualStyleBackColor = false;
                button.Text = quiet ? "勿扰" : "启用";
                button.AccessibleName = "接收模式 · " + button.Text;
                button.TextAlign = ContentAlignment.MiddleCenter;
                button.Padding = new Padding(8, 1, 8, 1);
                button.Margin = Padding.Empty;
                button.Cursor = Cursors.Hand;
                optionTip.SetToolTip(button, quiet ? "只记录组提醒，不弹窗或打开程序、网页。" : "接收组提醒，并按本机规则提示。");
                button.Click += delegate { SetQuiet(quiet); };
                modes.Controls.Add(button);
            }
            SyncMode();
            var reception = new FlowLayoutPanel { AutoSize = true, WrapContents = false,
                Anchor = AnchorStyles.Right, Margin = Padding.Empty };
            reception.Controls.Add(modeCaption);
            reception.Controls.Add(modes);
            footer.Controls.Add(reception, 2, 0);
            return footer;
        }

        private Label BuildFooterTip()
        {
            string[] messages = {
                "请勿频繁发送无意义的提醒，给同事留一份安静。",
                "合理使用，友善互助。",
                "免费公益，绿色无毒，请勿传播。",
                "忙到忘了喝水？拿起杯子，慢慢喝两口。",
                "刚做完一件事，正好起身走几步。",
                "把目光从屏幕移开，看看窗外最远的那棵树。",
                "放下鼠标，松松肩膀，让双手也歇一会儿。",
                "等文件加载的工夫，刚好伸个懒腰。",
                "忙了一阵，给自己留一分钟，安心歇会儿。",
                "提醒同事休息的时候，也记得照顾自己。"
            };
            var font = new Font(Font.FontFamily, 8.5f);
            var tip = new Label { Text = messages[0], AccessibleName = "关怀提示", AutoSize = true,
                Font = font, ForeColor = Color.FromArgb(99, 104, 100), UseMnemonic = false,
                Anchor = AnchorStyles.None, Margin = new Padding(4, 6, 4, 0) };
            int index = 0;
            var rotation = new Timer { Interval = 8000 };
            rotation.Tick += delegate {
                index = (index + 1) % messages.Length;
                tip.Text = messages[index];
            };
            tip.VisibleChanged += delegate { rotation.Enabled = tip.Visible; };
            tip.Disposed += delegate { rotation.Dispose(); font.Dispose(); };
            return tip;
        }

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
            modeCaption.Text = quiet ? "已启用勿扰模式" : "已启用接收";
            foreach (var button in new[] { enabledMode, quietMode })
            {
                bool selected = (button == quietMode) == quiet;
                button.Checked = selected;
                button.ForeColor = selected ? Color.White : ink;
                button.BackColor = selected ? accent : Color.White;
                button.FlatAppearance.CheckedBackColor = accent;
                button.FlatAppearance.MouseOverBackColor = selected ? accent : Sage.Selected;
            }
            foreach (var item in modeItems) item.Checked = (bool)item.Tag == quiet;
        }

        private async void ReceiveReminder(string senderId, string sender, string body, string group, long sentUtc)
        {
            if (group != DeviceGroups.BuiltIn || !profile.Data.Joined) return;
            MarkLastReminder(senderId, sentUtc);
            LogDelivery("收到", sender, body);
            if (profile.Data.DoNotDisturb) return;
            var rule = profile.Data.DefaultReceiveRule;
            long now = DateTime.UtcNow.Ticks;
            if (rule.SilenceMinutes > 0)
            {
                long last = profile.Data.LastAlertUtcTicks;
                if (last > 0 && last <= now && now - last < TimeSpan.FromMinutes(rule.SilenceMinutes).Ticks) return;
                profile.Data.LastAlertUtcTicks = now;
                try { profile.Save(); }
                catch (Exception ex) { status.Text = "静默状态保存失败 · " + ex.Message; }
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
                    status.Text = "启动失败 · " + ex.Message;
                    if (profile.Data.DoNotDisturb) return;
                }
            }
            ShowReminderBalloon(sender, body);
        }

        private void ShowReminderBalloon(string sender, string body)
        {
            tray.BalloonTipTitle = sender + " · " + Program.DisplayName;
            tray.BalloonTipText = body;
            tray.BalloonTipIcon = ToolTipIcon.Info;
            tray.ShowBalloonTip(5000);
        }
    }
}
