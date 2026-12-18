using System;
using System.Drawing;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private Form settingsDialog;
        private TableLayoutPanel settingsGrid;
        private ComboBox closeMode;
#if HOST
        private NumericUpDown capacityInput;

        private void AddCapacitySetting(int row)
        {
            capacityInput = new NumericUpDown { Minimum=1, Maximum=Preferences.MaxRoomCapacity,
                Value=profile.Data.RoomCapacity, Width=75, Anchor=AnchorStyles.Left,
                AccessibleName="组人数上限", Enabled=net==null && !leavingRoom };
            capacityInput.ValueChanged += delegate {
                int previous = profile.Data.RoomCapacity;
                if (previous == capacityInput.Value || !capacityInput.Enabled) return;
                profile.Data.RoomCapacity = (int)capacityInput.Value;
                try { profile.Save(); }
                catch (Exception ex)
                {
                    profile.Data.RoomCapacity = previous;
                    capacityInput.Value = previous;
                    MessageBox.Show(settingsDialog,ex.Message,"人数上限保存失败",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }
            };
            settingsGrid.Controls.Add(FieldLabel("组人数上限（含主机）"),0,row);
            settingsGrid.Controls.Add(capacityInput,1,row);
        }
#endif

        private void OpenLocalSettings()
        {
            if (settingsDialog == null) BuildLocalSettings();
            closeMode.SelectedIndex = (int)profile.Data.CloseAction;
            LoadRuleEditor();
            if (settingsDialog.ShowDialog(this) == DialogResult.OK && PendingReset != null)
            {
                quitting = true;
                Close();
            }
        }

        private void BuildLocalSettings()
        {
            settingsDialog = new Form { Text="本机设置", Font=Font, ForeColor=ink, BackColor=Color.White,
                FormBorderStyle=FormBorderStyle.FixedDialog, StartPosition=FormStartPosition.CenterParent,
                MinimizeBox=false, MaximizeBox=false, ShowInTaskbar=false, Padding=new Padding(10) };
            settingsGrid = Grid(2);
            settingsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            settingsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Row(settingsGrid,40); Row(settingsGrid,0); Row(settingsGrid,34);
#if HOST
            Row(settingsGrid,34);
            AddCapacitySetting(3);
#endif
            int footerRow = settingsGrid.RowCount;
            Row(settingsGrid,40);
            settingsDialog.Controls.Add(settingsGrid);
            settingsGrid.Controls.Add(FieldLabel("关闭主窗口时"),0,2);
            closeMode = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Width=152, Anchor=AnchorStyles.Left };
            closeMode.Items.AddRange(new object[] { "每次询问","最小化到托盘","完全退出" });
            closeMode.SelectionChangeCommitted += delegate {
                if (!SaveCloseAction((WindowCloseAction)closeMode.SelectedIndex, settingsDialog))
                {
                    closeMode.SelectedIndex = (int)profile.Data.CloseAction;
                }
            };
            settingsGrid.Controls.Add(closeMode,1,2);
            var clear = ActionButton("清除本地数据",delegate {
                if (ConfirmLocalReset(settingsDialog)) settingsDialog.DialogResult = DialogResult.OK;
            });
            clear.ForeColor=Color.FromArgb(153,57,48);
            var done = ActionButton("完成",delegate { settingsDialog.DialogResult=DialogResult.Cancel; },true);
            done.Anchor=AnchorStyles.Right;
            settingsGrid.Controls.Add(clear,0,footerRow); settingsGrid.Controls.Add(done,1,footerRow);
            settingsDialog.CancelButton=done;
            settingsDialog.FormClosing += delegate { FinishUrlEdit(true); };
            BuildNotificationEditor(settingsGrid);
        }

        private void ResizeSettings(bool opensWindow)
        {
            int fieldHeight=(int)programFields.RowStyles[2].Height;
            settingsGrid.RowStyles[1].Height=opensWindow ? fieldHeight*2 : 0;
            int height=settingsDialog.Padding.Vertical;
            foreach (RowStyle row in settingsGrid.RowStyles) height+=(int)row.Height;
            int width=Math.Max(392,TextRenderer.MeasureText("清除本地数据",Font).Width*5);
            settingsDialog.ClientSize=new Size(width,height+4);
        }

        private bool ConfirmLocalReset(Form owner)
        {
            string question = "清除本软件的本地数据并退出？";
#if DEBUG
            if (Program.LocalTest) question = "清除当前测试窗口的本地数据并退出？";
#endif
            if (MessageBox.Show(owner, question, "清除本地数据", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
            try { PendingReset = LocalDataReset.Prepare(profile); return true; }
            catch (Exception ex)
            {
                MessageBox.Show(owner, ex.Message, "暂时无法清除", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }
    }
}
