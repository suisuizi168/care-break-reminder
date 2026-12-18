#if HOST
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly TreeView groupTree = new TreeView();

        private void BuildDirectory()
        {
            var page=Page("设备/组",1);
            Row(page,42); FillRow(page);
            page.Controls.Add(BuildRoomActions(),0,0);
            groupTree.Dock=DockStyle.Fill; groupTree.HideSelection=true;
            groupTree.BorderStyle=BorderStyle.None; groupTree.ShowLines=false;
            groupTree.ShowPlusMinus=false; groupTree.ShowRootLines=false;
            groupTree.ItemHeight=Math.Max(28,Font.Height+8);
            groupTree.DrawMode=TreeViewDrawMode.OwnerDrawText; groupTree.DrawNode+=DrawMember;
            groupTree.MouseUp+=ShowMemberMenu;
            groupTree.Resize+=delegate { groupTree.Invalidate(); };
            page.Controls.Add(groupTree,0,1);
        }

        private void ShowMemberMenu(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            var room = net;
            var node = groupTree.GetNodeAt(e.Location);
            if (room == null || !room.Online || node == null || node.Name == profile.Data.Id) return;
            groupTree.SelectedNode = node;
            var menu = new ContextMenuStrip();
            menu.Items.Add("踢出", null, async delegate {
                if (net == room) await room.Kick(node.Name);
            });
            menu.Closed += delegate { BeginInvoke((Action)menu.Dispose); };
            menu.Show(groupTree, e.Location);
        }

        private void PaintPeers()
        {
            groupTree.BeginUpdate();
            groupTree.Nodes.Clear();
            if (net!=null)
                foreach (var member in net.Members)
                    groupTree.Nodes.Add(member.Id,member.Name+(member.Id==profile.Data.Id ? "（主机）" : ""));
            groupTree.EndUpdate();
        }

        private void MarkLastReminder(string senderId, long sentUtc)
        {
            var data = profile.Data;
            if (sentUtc < data.LastReminderSentUtc || (sentUtc == data.LastReminderSentUtc &&
                string.CompareOrdinal(senderId, data.LastReminderSenderId) <= 0)) return;
            data.LastReminderSenderId = senderId;
            data.LastReminderSentUtc = sentUtc;
            groupTree.Invalidate();
            try { profile.Save(); }
            catch (Exception ex) { status.Text = "最近提醒成员保存失败 · " + ex.Message; }
        }

        private void DrawMember(object sender, DrawTreeNodeEventArgs e)
        {
            var row = Rectangle.FromLTRB(e.Bounds.Left, e.Bounds.Top, groupTree.ClientSize.Width, e.Bounds.Bottom);
            if (row.Width <= 0 || row.Height <= 0) return;
            bool focused = e.Node.IsSelected && groupTree.Focused;
            using (var brush = new SolidBrush(focused ? Sage.Selected : groupTree.BackColor))
                e.Graphics.FillRectangle(brush, row);

            using (var divider=new Pen(Sage.Line))
                e.Graphics.DrawLine(divider,row.Left,row.Bottom-1,row.Right,row.Bottom-1);
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            var name = row;
            if (e.Node.Name == profile.Data.LastReminderSenderId)
            {
                const string marker = "上一次提醒";
                using (var small = new Font(groupTree.Font.FontFamily, groupTree.Font.Size * 0.88f))
                {
                    int width = TextRenderer.MeasureText(e.Graphics, marker, small).Width;
                    var tag = new Rectangle(row.Right - width - 5, row.Top, width, row.Height);
                    name.Width = Math.Max(0, tag.Left - row.Left - 5);
                    TextRenderer.DrawText(e.Graphics, marker, small, tag, Sage.Muted, flags | TextFormatFlags.Right);
                }
            }
            TextRenderer.DrawText(e.Graphics, e.Node.Text, groupTree.Font, name, groupTree.ForeColor,
                flags | TextFormatFlags.EndEllipsis);
        }

    }
}
#endif
