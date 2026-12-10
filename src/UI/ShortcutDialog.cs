using System;
using System.Drawing;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed class ShortcutDialog : Form
    {
        private readonly TextBox input = new TextBox();
        private readonly Label feedback = new Label();

        internal ShortcutDialog(string current, Func<string, string> save)
        {
            Text = "设置快捷键";
            Font = new Font("Microsoft YaHei UI", 9.5f);
            BackColor = Color.White;
            ForeColor = Sage.Ink;
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            var layout = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 3, RowCount = 4, Padding = new Padding(10, 8, 10, 6), Margin = Padding.Empty };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var hint = new Label { Text = "按下组合键，如 Ctrl + Shift + A", AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
            layout.Controls.Add(hint, 0, 0);
            layout.SetColumnSpan(hint, 3);
            input.ReadOnly = true;
            input.AccessibleName = "发送快捷键";
            input.BackColor = Color.White;
            input.MinimumSize = new Size(234, 0);
            input.Dock = DockStyle.Fill;
            input.Margin = Padding.Empty;
            layout.Controls.Add(input, 0, 1);
            layout.SetColumnSpan(input, 3);
            feedback.AutoSize = true;
            feedback.MaximumSize = new Size(234, 0);
            feedback.Margin = new Padding(0, 4, 0, 0);
            layout.Controls.Add(feedback, 0, 2);
            layout.SetColumnSpan(feedback, 3);
            DisplayShortcut(current);
            input.KeyDown += CaptureShortcut;
            var clear = new TextAction { Text = "清除" };
            clear.Click += delegate { DisplayShortcut("无"); input.Focus(); };
            var ok = new TextAction { Text = "保存" };
            ok.Click += delegate {
                string error = save(input.Text);
                if (error == null) DialogResult = DialogResult.OK;
                else { feedback.Text = error; feedback.Visible = true; input.Focus(); }
            };
            var cancel = new TextAction { Text = "取消", DialogResult = DialogResult.Cancel };
            var buttons = new[] { clear, ok, cancel };
            for (int i = 0; i < buttons.Length; i++)
            {
                var button = buttons[i];
                button.AutoSize = true;
                button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                button.Margin = new Padding(0, 4, 0, 0);
                button.Anchor = AnchorStyles.Left;
                layout.Controls.Add(button, i, 3);
            }
            Controls.Add(layout);
            AcceptButton = ok;
            CancelButton = cancel;
            Shown += delegate { input.Focus(); };
        }

        internal void DisplayShortcut(string value)
        {
            input.Text = value;
            feedback.Visible = false;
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
