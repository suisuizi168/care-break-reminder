using System;
using System.Drawing;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed class ShortcutDialog : Form
    {
        private readonly TextBox input = new TextBox();
        private readonly Label feedback = new Label();

        internal ShortcutDialog(string group, string current, Func<string, string> save)
        {
            Text = "快捷键 · " + group;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            BackColor=Sage.Canvas; ForeColor=Sage.Ink;
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            ClientSize = new Size(388, 172);
            Controls.Add(new Label { Text = "按下用于发送通知的组合键", AutoSize = true, Location = new Point(16, 14) });
            input.ReadOnly = true;
            input.AccessibleName = "发送快捷键";
            input.SetBounds(16, 42, 356, 28);
            feedback.SetBounds(16, 77, 356, 40);
            DisplayShortcut(current);
            input.KeyDown += CaptureShortcut;
            var clear = new SageButton { Text = "清除" };
            clear.SetBounds(16, 124, 74, 32);
            clear.Click += delegate { DisplayShortcut("无"); input.Focus(); };
            var ok = new SageButton { Text = "保存" };
            ok.SetBounds(212, 124, 74, 32);
            ok.Click += delegate {
                string error = save(input.Text);
                if (error == null) DialogResult = DialogResult.OK;
                else { feedback.Text = error; input.Focus(); }
            };
            var cancel = new SageButton { Text = "取消", DialogResult = DialogResult.Cancel };
            cancel.SetBounds(298, 124, 74, 32);
            Controls.AddRange(new Control[] { input, feedback, clear, ok, cancel });
            Sage.StyleButton(ok,true);
            AcceptButton = ok;
            CancelButton = cancel;
            Shown += delegate { input.Focus(); };
        }

        internal void DisplayShortcut(string value)
        {
            input.Text = value;
            feedback.Text = "可使用 Ctrl、Alt 或 Shift 搭配其他按键。";
        }

        private void CaptureShortcut(object sender, KeyEventArgs e)
        {
            if (e.Modifiers == Keys.None && (e.KeyCode == Keys.Tab || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape)) return;
            e.SuppressKeyPress = true;
            if (e.Modifiers == Keys.None && (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back)) { DisplayShortcut("无"); return; }
            if (e.Modifiers == Keys.None || e.KeyCode == Keys.Menu || e.KeyCode == Keys.ControlKey ||
                e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin) return;
            DisplayShortcut((e.Control ? "Ctrl+" : "") + (e.Alt ? "Alt+" : "") +
                (e.Shift ? "Shift+" : "") + e.KeyCode);
        }
    }
}
