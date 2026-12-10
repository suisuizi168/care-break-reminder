using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly TreeView groupTree = new TreeView();
        private static readonly StringComparer GroupNames = DeviceGroups.Comparer;

        private void BuildDirectory()
        {
            var page=Page("  设备/组  ",2);
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            FillRow(page); FillRow(page);
            var members=Grid(1); Row(members,38); FillRow(members);
            members.Controls.Add(LabelOf("组成员",12,true),0,0);
            groupTree.Dock=DockStyle.Fill; groupTree.HideSelection=true;
            groupTree.BorderStyle=BorderStyle.None; groupTree.LineColor=Sage.Line;
            groupTree.ItemHeight=Math.Max(30, Font.Height+10);
            groupTree.DrawMode=TreeViewDrawMode.OwnerDrawText; groupTree.DrawNode+=DrawMember;
            groupTree.Resize+=delegate { groupTree.Invalidate(); };
            members.Controls.Add(groupTree,0,1);
            var left=Card(members,new Padding(12,8,12,8),new Padding(0,0,5,0));
            page.Controls.Add(left,0,0); page.SetRowSpan(left,2);
            page.Controls.Add(BuildActions(true),1,0); page.Controls.Add(BuildActions(false),1,1);
            PaintPeers();
        }

        private void PaintPeers()
        {
            bool expand=groupTree.Nodes.Count==0 || groupTree.Nodes[0].IsExpanded;
            groupTree.BeginUpdate(); groupTree.Nodes.Clear();
            if (net!=null && net.Members.Length>0)
            {
                var root=groupTree.Nodes.Add(DeviceGroups.BuiltIn,DeviceGroups.BuiltIn);
                string host=net.Members[0].Id;
                foreach (var member in net.Members)
                {
                    bool self=member.Id==profile.Data.Id;
                    string role=member.Id==host ? (self ? "（主机 · 本机）" : "（主机）") : self ? "（本机）" : "";
                    root.Nodes.Add(member.Id,member.Name+role);
                }
                if (expand) root.Expand();
            }
            groupTree.EndUpdate(); UpdateGroupActions();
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

            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            var name = row;
            if (e.Node.Parent != null && e.Node.Name == profile.Data.LastReminderSenderId)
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
