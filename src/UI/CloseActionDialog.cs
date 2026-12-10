using System.Drawing;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed class CloseActionDialog : Form
    {
        private readonly CheckBox remember = new CheckBox { Text = "记住我的选择", AutoSize = true };
        internal bool RememberChoice { get { return remember.Checked; } }

        internal CloseActionDialog(bool host)
        {
            Text = "关闭" + Program.DisplayName;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            BackColor=Sage.Canvas; ForeColor=Sage.Ink;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(366, 152);
            Controls.Add(new Label {
                Location = new Point(16, 16), Size = new Size(334, 44),
                Text = host ? "最小化到托盘后仍可转发提醒。完全退出将解散当前组。" : "最小化后仍可接收提醒、执行定时任务。完全退出将停止本次运行。"
            });
            remember.Location = new Point(16, 66);
            Controls.Add(remember);
            var hide = new SageButton { Text = "最小化到托盘", DialogResult = DialogResult.Yes };
            var exit = new SageButton { Text = "完全退出", DialogResult = DialogResult.OK };
            hide.SetBounds(112, 102, 126, 34);
            exit.SetBounds(248, 102, 100, 34);
            Controls.AddRange(new Control[] { hide, exit });
            Sage.StyleButton(hide,true);
            AcceptButton = hide;
            ActiveControl = hide;
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData != Keys.Escape) return base.ProcessDialogKey(keyData);
            DialogResult = DialogResult.Cancel;
            return true;
        }
    }
}
