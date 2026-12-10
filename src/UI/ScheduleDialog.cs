using System;
using System.Drawing;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed class ScheduleDialog : Form
    {
        private readonly DateTimePicker date = new DateTimePicker { Format = DateTimePickerFormat.Custom,
            CustomFormat = "yyyy-MM-dd", AccessibleName = "发送日期" };
        private readonly ComboBox hour = TimePart("发送小时", 24), minute = TimePart("发送分钟", 60);
        private readonly Label feedback = new Label { AutoEllipsis = true, ForeColor = Sage.Muted };
        private readonly Button[] shortcuts = new Button[4];

        internal ScheduleDialog(bool joined, DateTime? previous, Func<DateTime, string> save)
        {
            Text = previous.HasValue ? "编辑定时计划" : "定时计划";
            Font = new Font("Microsoft YaHei UI", 9.5f);
            BackColor = Sage.Canvas; ForeColor = Sage.Ink;
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            ClientSize = new Size(424, 259);
            AddLabel("通知组  ·  " + DeviceGroups.BuiltIn, 16, 13);
            AddLabel("快捷时间", 16, 49);
            int[] delays = { 5, 15, 30, 60 };
            for (int i = 0; i < delays.Length; i++)
            {
                int delay = delays[i];
                var button = new SageButton { Text = delay == 60 ? "1 小时后" : delay + " 分钟后" };
                button.SetBounds(16 + i * 100, 73, 93, 33);
                shortcuts[i] = button;
                button.Click += delegate {
                    SetTime(DateTime.Now.AddMinutes(delay));
                    Highlight(button);
                };
                Controls.Add(button);
            }
            AddLabel("发送时间", 16, 121);
            date.SetBounds(16, 147, 148, 28);
            hour.SetBounds(181, 147, 65, 28); AddLabel("时", 250, 150);
            minute.SetBounds(284, 147, 65, 28); AddLabel("分", 353, 150);
            EventHandler timeChanged = delegate {
                Highlight(null);
                if (joined) feedback.Text = string.Empty;
            };
            date.ValueChanged += timeChanged;
            hour.SelectedIndexChanged += timeChanged;
            minute.SelectedIndexChanged += timeChanged;
            DateTime initial = previous ?? DateTime.Now.AddMinutes(5);
            if (initial < date.MinDate || initial > date.MaxDate) initial = DateTime.Now.AddMinutes(5);
            SetTime(initial);
            if (!previous.HasValue) Highlight(shortcuts[0]);

            feedback.SetBounds(16, 180, 392, 26);
            var ok = new SageButton { Text = "保存计划", Enabled = joined };
            var cancel = new SageButton { Text = "取消", DialogResult = DialogResult.Cancel };
            ok.SetBounds(215, 210, 98, 33); cancel.SetBounds(323, 210, 85, 33);
            Controls.AddRange(new Control[] { date, hour, minute, feedback, ok, cancel });
            if (!joined) feedback.Text = "先加入群组，即可保存计划。";
            ok.Click += delegate {
                var due = date.Value.Date.AddHours(hour.SelectedIndex).AddMinutes(minute.SelectedIndex);
                if (TimeZoneInfo.Local.IsInvalidTime(due) || due.ToUniversalTime() <= DateTime.UtcNow)
                { feedback.Text = "请选择未来的时间。"; return; }
                string error = save(due);
                if (error == null) DialogResult = DialogResult.OK;
                else feedback.Text = error;
            };
            Sage.StyleButton(ok, true);
            AcceptButton = ok; CancelButton = cancel;
        }

        private static ComboBox TimePart(string name, int count)
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = name, IntegralHeight = true, MaxDropDownItems = 12 };
            for (int i = 0; i < count; i++) box.Items.Add(i.ToString("00"));
            return box;
        }

        private void AddLabel(string text, int x, int y)
        {
            Controls.Add(new Label { Text = text, AutoSize = true, Location = new Point(x, y) });
        }

        private void SetTime(DateTime value)
        {
            long remainder = value.Ticks % TimeSpan.TicksPerMinute;
            if (remainder != 0) value = value.AddTicks(TimeSpan.TicksPerMinute - remainder);
            date.Value = value.Date;
            hour.SelectedIndex = value.Hour;
            minute.SelectedIndex = value.Minute;
        }

        private void Highlight(Button selected)
        {
            foreach (var button in shortcuts)
            {
                button.BackColor = button == selected ? Sage.Selected : Color.White;
                button.FlatAppearance.BorderColor = button == selected ? Sage.Accent : Sage.Line;
                button.Invalidate();
            }
        }
    }
}
