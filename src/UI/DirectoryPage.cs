using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly ListView devices = new ListView();
        private readonly TreeView groupTree = new TreeView();
        private readonly Form deviceDialog = new Form();
        private readonly Button directoryRefresh = new SageButton();
        private readonly ContextMenuStrip groupMenu = new ContextMenuStrip();
        private readonly Label directoryFeedback = new Label();
        private Network refreshingNetwork;
        private Peer[] lastDirectory;
        private string[] lastMemberships;
        private string lastName;
        private static readonly StringComparer GroupNames = DeviceGroups.Comparer;

        private void BuildDirectory()
        {
            var page = Page("  设备/组  ", 2);
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            Row(page, localTest ? 0 : 51); FillRow(page);
            var members=Grid(1);members.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Row(members,42);FillRow(members);Row(members,29);
            page.Controls.Add(Card(members,new Padding(11,8,10,6),new Padding(0,0,5,0)),0,1);
            if (!localTest) AddAdapterPicker(page);
            var heading = Grid(2);
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            heading.Margin = Padding.Empty;
            heading.Controls.Add(LabelOf("组成员", 12, true), 0, 0);
            var openDevices = ActionButton("局域设备列表", delegate { deviceDialog.ShowDialog(this); });
            openDevices.Anchor = AnchorStyles.Right;
            heading.Controls.Add(openDevices, 1, 0);
            members.Controls.Add(heading, 0, 0);
            BuildDeviceDialog();
            groupTree.Dock = DockStyle.Fill;
            groupTree.HideSelection = true;
            groupTree.GotFocus += delegate { groupTree.Invalidate(); };
            groupTree.LostFocus += delegate { groupTree.Invalidate(); };
            groupTree.MouseDown += delegate(object sender, MouseEventArgs e) {
                if (groupTree.GetNodeAt(e.Location) == null) groupTree.SelectedNode = null;
            };
            groupTree.ShowNodeToolTips = true;
            groupTree.DrawMode = TreeViewDrawMode.OwnerDrawText;
            groupTree.DrawNode += DrawMember;
            groupTree.Resize += delegate { groupTree.Invalidate(); };
            groupTree.NodeMouseDoubleClick += delegate(object sender, TreeNodeMouseClickEventArgs e) {
                if (e.Button == MouseButtons.Left && e.Node.Parent == null && e.Node.Bounds.Contains(e.Location) &&
                    !profile.Data.Memberships.Contains(e.Node.Name, GroupNames)) SetMembership(e.Node.Name, true);
            };
            var leave = groupMenu.Items.Add("退出组");
            leave.Click += delegate {
                var group = groupMenu.Tag as string;
                if (group != null && profile.Data.Memberships.Contains(group, GroupNames)) SetMembership(group, false);
            };
            groupTree.NodeMouseClick += delegate(object sender, TreeNodeMouseClickEventArgs e) {
                if (e.Button != MouseButtons.Right || e.Node.Parent != null || !e.Node.Bounds.Contains(e.Location)) return;
                groupTree.SelectedNode = e.Node;
                if (!profile.Data.Memberships.Contains(e.Node.Name, GroupNames)) return;
                groupMenu.Tag = e.Node.Name;
                groupMenu.Show(groupTree, e.Location);
            };
            groupTree.Margin = new Padding(2,5,2,2);
            groupTree.BorderStyle=BorderStyle.None;groupTree.ForeColor=Sage.Ink;groupTree.LineColor=Sage.Line;
            groupTree.ItemHeight = Math.Max(30, Font.Height + 10);
            members.Controls.Add(groupTree, 0, 1);
            var hint = LabelOf("双击组名加入，右键组名退出。", 9);
            hint.ForeColor=Sage.Muted;members.Controls.Add(hint,0,2);
            page.Controls.Add(BuildGroupActions(),1,1);
            PaintPeers();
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

        private void BuildDeviceDialog()
        {
            deviceDialog.Text = "局域设备列表";
            deviceDialog.Font = Font;
            deviceDialog.AutoScaleMode = AutoScaleMode.Dpi;
            deviceDialog.StartPosition = FormStartPosition.CenterParent;
            deviceDialog.ShowInTaskbar = false;
            deviceDialog.MinimizeBox = false;
            deviceDialog.BackColor = Sage.Canvas;
            deviceDialog.ClientSize = new Size(540, 350);
            deviceDialog.MinimumSize = new Size(430, 260);
            var layout = Grid(1);
            layout.Padding = new Padding(14);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            FillRow(layout); Row(layout, 44);
            InitList(devices, "设备名称", 235, "IPv4 地址", 215);
            layout.Controls.Add(devices, 0, 0);
            var footer = Grid(2);
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            directoryFeedback.Dock = DockStyle.Fill;
            directoryFeedback.TextAlign = ContentAlignment.MiddleLeft;
            directoryFeedback.ForeColor = accent;
            footer.Controls.Add(directoryFeedback, 0, 0);
            var refresh = ActionButton("刷新", RefreshPeers, true, directoryRefresh);
            refresh.Anchor = AnchorStyles.Right;
            footer.Controls.Add(refresh, 1, 0);
            layout.Controls.Add(footer, 0, 1);
            deviceDialog.Controls.Add(layout);
            deviceDialog.VisibleChanged += delegate {
                if (deviceDialog.Visible) RefreshPeers();
            };
        }

        private void RefreshPeers()
        {
            if (!localTest) EnsureConnectionForRefresh();
            RefreshDirectoryView(net);
        }

        private async void RefreshDirectoryView(Network owner)
        {
            if (IsDisposed || Disposing || net != owner || owner == null || refreshingNetwork == owner) return;
            refreshingNetwork = owner;
            directoryRefresh.Enabled = false;
            ShowRefreshResult("正在刷新…");
            try
            {
                await owner.RefreshDirectory();
                if (IsDisposed || Disposing || net != owner) return;
                PaintPeers();
                int count = owner.Peers.Count;
                ShowRefreshResult(owner.Lan && count == 0
                    ? "未发现设备 · 请核对两端网卡和子网。"
                    : "刷新完成 · 设备列表共 " + count + " 台。");
            }
            catch (Exception ex)
            {
                if (net == owner) ShowRefreshResult("刷新失败 · " + ex.Message);
            }
            finally
            {
                if (refreshingNetwork == owner)
                {
                    refreshingNetwork = null;
                    directoryRefresh.Enabled = !busy;
                }
            }
        }

        private void ShowRefreshResult(string text)
        {
            directoryFeedback.Text = text;
        }

        private void PaintDirectory(Peer[] online)
        {
            var local = profile.Data;
            if (lastDirectory != null && lastDirectory.Length == online.Length &&
                lastName == local.Name && lastMemberships.SequenceEqual(local.Memberships, GroupNames) &&
                lastDirectory.Zip(online, (a, b) => a.Id == b.Id && a.Name == b.Name &&
                    a.Address == b.Address && (!local.Joined || net.IsCurrentMember(a) == net.IsCurrentMember(b))).All(equal => equal)) return;

            lastDirectory = online;
            lastName = local.Name;
            lastMemberships = local.Memberships;
            string selectedDevice = devices.SelectedItems.Count == 0 ? null : devices.SelectedItems[0].Name;
            devices.BeginUpdate();
            devices.Items.Clear();
            foreach (var peer in online)
            {
                var item = new ListViewItem(new[] { peer.Name, peer.Address }) { Name = peer.Id };
                devices.Items.Add(item);
                item.Selected = peer.Id == selectedDevice;
            }
            devices.EndUpdate();

            const string group = DeviceGroups.BuiltIn;
            bool existed = groupTree.Nodes.Count > 0;
            var root = existed ? groupTree.Nodes[0] : groupTree.Nodes.Add(group, group);
            bool expand = !existed || root.IsExpanded || root.Nodes.Count == 0;
            string selectedId = groupTree.SelectedNode != null ? groupTree.SelectedNode.Name : null;
            groupTree.BeginUpdate();
            root.Nodes.Clear();
            root.ToolTipText = local.Joined ? "右键组名可退出" : "双击组名可加入";
            if (local.Joined)
            {
                root.Nodes.Add(local.Id, local.Name + "（本机）");
                foreach (var peer in online.Where(p => net.IsCurrentMember(p)))
                    root.Nodes.Add(peer.Id, peer.Name);
            }
            if (expand) root.Expand();
            groupTree.SelectedNode = selectedId != null && root.Nodes.ContainsKey(selectedId) ? root.Nodes[selectedId] : selectedId == group ? root : null;
            groupTree.EndUpdate();
            UpdateGroupActions();
        }

        private void SetMembership(string value, bool join)
        {
            var data = profile.Data;
            var previous = data.Memberships;
            var bindings = data.GroupShortcuts;
            if (value != DeviceGroups.BuiltIn || join == data.Joined) return;
            data.Memberships = join ? new[] { value } : new string[0];
            if (!join) data.GroupShortcuts = new GroupShortcut[0];
            try { profile.Save(); }
            catch (Exception ex)
            {
                data.Memberships = previous;
                data.GroupShortcuts = bindings;
                status.Text = "组信息保存失败 · " + ex.Message;
                return;
            }
            if (net != null) net.AnnounceMembership();
            if (!join) ReleaseKey(RegisteredId(value));
            PaintPeers();
            var root = groupTree.Nodes.Cast<TreeNode>().FirstOrDefault(node => GroupNames.Equals(node.Name, value));
            if (root != null) { root.Expand(); groupTree.SelectedNode = root; }
            status.Text = (join ? "已加入「" : "已退出「") + value + "」。";
            if (join) RegisterInitial();
        }
    }
}
