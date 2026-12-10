using System;
using System.Drawing;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private void OpenLocalSettings()
        {
            using (var dialog = new Form { Text = "本机设置", Font = Font, ForeColor = ink, BackColor = Sage.Canvas,
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                AutoScaleMode = AutoScaleMode.Dpi, ClientSize = new Size(496, localTest ? 246 : 298),
                MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false })
            {
                var grid = Grid(2);
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                Row(grid, 30); Row(grid, 38); Row(grid, 18); Row(grid, 30); Row(grid, 42);
                if (!localTest) Row(grid, 52);
                FillRow(grid);
                dialog.Padding=new Padding(10);
                grid.Padding=new Padding(14,5,14,4);
                dialog.Controls.Add(Card(grid,new Padding(4),Padding.Empty));
                grid.Controls.Add(LabelOf("窗口行为", 11, true), 0, 0);
                grid.Controls.Add(FieldLabel("关闭主窗口时"), 0, 1);
                var mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 152,
                    AccessibleName = "关闭主窗口时", Anchor = AnchorStyles.Right };
                mode.Items.AddRange(new object[] { "每次询问", "最小化到托盘", "完全退出" });
                mode.SelectedIndex = (int)profile.Data.CloseAction;
                mode.SelectionChangeCommitted += delegate {
                    if (!SaveCloseAction((WindowCloseAction)mode.SelectedIndex))
                    {
                        mode.SelectedIndex = (int)profile.Data.CloseAction;
                        MessageBox.Show(dialog, status.Text, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                };
                grid.Controls.Add(mode, 1, 1);
                var line = new Panel { BackColor = Color.FromArgb(221, 229, 228), Height = 1,
                    Anchor = AnchorStyles.Left | AnchorStyles.Right };
                grid.Controls.Add(line, 0, 2); grid.SetColumnSpan(line, 2);
                grid.Controls.Add(LabelOf("本地数据", 11, true), 0, 3);
                grid.Controls.Add(FieldLabel("清除缓存并恢复初始设置"), 0, 4);
                var clear = ActionButton("清除本地数据", delegate {
                    if (ConfirmLocalReset(dialog)) dialog.DialogResult = DialogResult.OK;
                });
                clear.Anchor = AnchorStyles.Right; clear.ForeColor = Color.FromArgb(153, 57, 48);
                clear.FlatAppearance.BorderColor = Color.FromArgb(221, 191, 187);
                grid.Controls.Add(clear, 1, 4);
                var done = new SageButton { Text = "完成", DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat,
                    Anchor = AnchorStyles.Right, AutoSize = true };
                done.FlatAppearance.BorderSize = 0; done.ForeColor = accent;
                if (!localTest)
                {
                    grid.Controls.Add(FieldLabel("在本机模拟两台设备收发通知"), 0, 5);
                    var test = ActionButton("本机测试", OpenLocalTest);
                    test.Anchor = AnchorStyles.Right;
                    grid.Controls.Add(test, 1, 5);
                }
                grid.Controls.Add(done, 1, localTest ? 5 : 6); dialog.CancelButton = done;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
            }
            quitting = true;
            Close();
        }

        private bool ConfirmLocalReset(Form owner)
        {
            string scope = localTest ? "当前测试窗口" : "本软件";
            string question = "清除" + scope + "的本地数据并退出？\n下次打开将恢复到首次使用状态。";
            if (MessageBox.Show(owner, question, "清除本地数据", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
            try { PendingReset = LocalDataReset.Prepare(profile, localTest, Program.ProfileName); return true; }
            catch (Exception ex)
            {
                MessageBox.Show(owner, ex.Message, "暂时无法清除", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }
    }
}
