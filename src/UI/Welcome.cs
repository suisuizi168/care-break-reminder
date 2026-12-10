using System;
using System.Drawing;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private bool ConfirmWelcome()
        {
            if (profile.Data.WelcomeAcknowledged) return true;
            using (var dialog = new Form { Text = Program.DisplayName, Font = Font, ForeColor = ink,
                BackColor = Sage.Canvas, FormBorderStyle = FormBorderStyle.FixedDialog, ControlBox = false,
                ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.Dpi,
                ClientSize = new Size(478, 267) })
            {
                var layout = Grid(1);
                layout.Padding = new Padding(22, 14, 22, 12);
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                Row(layout, 42); FillRow(layout); Row(layout, 45);
                layout.Controls.Add(LabelOf("忙里歇一会儿，也提醒身边的人", 14, true), 0, 0);
                var note = new Label { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0),
                    Text = "这是一个让同事彼此关照的小工具。加入组后，你可以给组里的伙伴发个提醒：喝口水，起身活动一下，或把目光从屏幕移向远处，让眼睛歇一会儿。\r\n\r\n手头正忙也没关系，按自己的节奏来。愿你在认真工作的同时，也被好好照顾。" };
                layout.Controls.Add(note, 0, 1);
                var ok = ActionButton("确认", delegate { dialog.DialogResult = DialogResult.OK; }, true);
                ok.Anchor = AnchorStyles.Right; layout.Controls.Add(ok, 0, 2);
                dialog.Padding=new Padding(12); dialog.Controls.Add(Card(layout,new Padding(2),Padding.Empty)); dialog.AcceptButton = ok;
                if (dialog.ShowDialog(this) != DialogResult.OK) return false;
            }
            profile.Data.WelcomeAcknowledged = true;
            try { profile.Save(); }
            catch (Exception ex)
            {
                profile.Data.WelcomeAcknowledged = false;
                Info("首次使用状态保存失败 · " + ex.Message);
                return false;
            }
            return true;
        }
    }
}
