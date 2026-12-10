using System;
using System.Drawing;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly LinkLabel deviceName = new LinkLabel();
        private readonly TextBox nameEditor = new TextBox();
        private bool editingName;

        private Control BuildDeviceNameEditor()
        {
            var panel = new Panel { Dock = DockStyle.Fill };
            deviceName.Text = profile.Data.Name;
            deviceName.AccessibleName = "编辑设备名称";
            deviceName.Padding = Padding.Empty;
            deviceName.LinkBehavior = LinkBehavior.HoverUnderline;
            deviceName.LinkColor = deviceName.ActiveLinkColor = deviceName.VisitedLinkColor = accent;
            deviceName.UseMnemonic = false;
            deviceName.AutoEllipsis = true;
            deviceName.TextAlign = ContentAlignment.MiddleRight;
            nameEditor.AccessibleName = "设备名称";
            nameEditor.MaxLength = 42;
            nameEditor.TextAlign = HorizontalAlignment.Right;
            nameEditor.Visible = false;
            panel.Controls.AddRange(new Control[] { deviceName, nameEditor });
            panel.Resize += delegate { LayoutNameEditor(panel); };
            deviceName.TextChanged += delegate { LayoutNameEditor(panel); };
            LayoutNameEditor(panel);
            deviceName.LinkClicked += delegate {
                editingName = true;
                nameEditor.Text = profile.Data.Name;
                nameEditor.Visible = true;
                deviceName.Visible = false;
                nameEditor.BringToFront();
                nameEditor.Focus();
                nameEditor.SelectAll();
                Application.AddMessageFilter(this);
            };
            nameEditor.Leave += delegate { FinishNameEdit(true); };
            Deactivate += delegate { FinishNameEdit(true); };
            nameEditor.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Escape) return;
                e.SuppressKeyPress = true;
                FinishNameEdit(e.KeyCode == Keys.Enter);
                deviceName.Focus();
            };
            return panel;
        }

        private void LayoutNameEditor(Panel panel)
        {
            var text = deviceName.GetPreferredSize(Size.Empty);
            int width = Math.Min(panel.ClientSize.Width, text.Width);
            deviceName.SetBounds(panel.ClientSize.Width - width, (panel.ClientSize.Height - text.Height) / 2,
                width, text.Height);
            nameEditor.SetBounds(0, (panel.ClientSize.Height - nameEditor.PreferredHeight) / 2,
                panel.ClientSize.Width, nameEditor.PreferredHeight);
        }

        public bool PreFilterMessage(ref Message message)
        {
            const int leftDown = 0x201, rightDown = 0x204, middleDown = 0x207, titleDown = 0xA1;
            if (editingName && (message.Msg == leftDown || message.Msg == rightDown ||
                message.Msg == middleDown || message.Msg == titleDown))
            {
                var clicked = Control.FromChildHandle(message.HWnd);
                if (clicked != null && clicked != nameEditor && clicked.FindForm() == this)
                    FinishNameEdit(true);
            }
            return false;
        }

        private void FinishNameEdit(bool save)
        {
            if (!editingName) return;
            editingName = false;
            Application.RemoveMessageFilter(this);
            string old = profile.Data.Name;
            string value = nameEditor.Text.Trim();
            if (save && value.Length == 0) status.Text = "名称不能为空，已保留原名。";
            else if (save && value != old)
            {
                profile.Data.Name = value;
                try { profile.Save(); }
                catch (Exception ex) { profile.Data.Name = old; status.Text = "设备名保存失败 · " + ex.Message; }
                if (net != null && net.Lan && profile.Data.Name != old) net.AnnounceToContacts();
                PaintPeers();
            }
            deviceName.Text = profile.Data.Name;
            deviceName.Visible = true;
            nameEditor.Visible = false;
        }
    }
}
