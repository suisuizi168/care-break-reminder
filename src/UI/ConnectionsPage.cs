using System;
using System.Linq;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly ComboBox adapters = new ComboBox();
        private bool loadingAdapters;
        private volatile bool addressChanged;

        private void NetworkAddressChanged(object sender, EventArgs e) { addressChanged = true; }

        private void AddAdapterPicker(TableLayoutPanel page)
        {
            var row = Grid(2);
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.Controls.Add(new Label { Text = "本机网卡 / IP", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            adapters.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            adapters.DropDownStyle = ComboBoxStyle.DropDownList;
            adapters.AccessibleName = "本机网卡 / IP";
            adapters.SelectedIndexChanged += delegate {
                if (loadingAdapters) return;
                var selected = adapters.SelectedItem as Adapter;
                if (selected == null) return;
                profile.Data.AdapterAddress = selected.Address.ToString();
                profile.Data.AdapterId = selected.InterfaceId;
                ApplyConnection();
                try { profile.Save(); } catch (Exception ex) { status.Text = "网卡选择保存失败 · " + ex.Message; }
            };
            row.Controls.Add(adapters, 1, 0);
            var card=Card(row,new Padding(12,4,12,4),new Padding(0,0,0,7));
            page.Controls.Add(card,0,0);page.SetColumnSpan(card,2);
        }

        private void InitializeConnection()
        {
            if (!localTest)
            {
                System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += NetworkAddressChanged;
                LoadAdapters();
            }
            ApplyConnection();
        }

        private bool LoadAdapters()
        {
            var previous = adapters.SelectedItem as Adapter;
            loadingAdapters = true;
            try
            {
                var available = Adapter.Available().ToArray();
                adapters.Items.Clear();
                adapters.Items.AddRange(available);
                var selected = string.IsNullOrEmpty(profile.Data.AdapterAddress) ? available.FirstOrDefault()
                    : available.FirstOrDefault(a => a.Address.ToString() == profile.Data.AdapterAddress &&
                        (profile.Data.AdapterId == null || a.InterfaceId == profile.Data.AdapterId));
                if (selected == null && !string.IsNullOrEmpty(profile.Data.AdapterId))
                    selected = available.FirstOrDefault(a => a.InterfaceId == profile.Data.AdapterId);
                adapters.SelectedItem = selected;
                if (selected != null) { profile.Data.AdapterAddress = selected.Address.ToString(); profile.Data.AdapterId = selected.InterfaceId; }
            }
            catch (Exception ex) { adapters.Items.Clear(); status.Text = "网卡读取失败 · " + ex.Message; }
            finally { loadingAdapters = false; }
            var current = adapters.SelectedItem as Adapter;
            return previous == null || current == null || !previous.Address.Equals(current.Address) ||
                previous.InterfaceIndex != current.InterfaceIndex || !previous.Mask.Equals(current.Mask);
        }

        private void EnsureConnectionForRefresh()
        {
            if (busy) return;
            if (LoadAdapters() || net == null) ApplyConnection();
            if (net == null) status.Text = directoryFeedback.Text;
        }

        private void ApplyConnection()
        {
            var old = net;
            net = null;
            if (old != null) old.Dispose();
            refreshingNetwork = null;
            directoryRefresh.Enabled = true;
            PaintPeers();
            var adapter = adapters.SelectedItem as Adapter;
            if (!localTest && adapter == null)
            {
                directoryFeedback.Text = "请选择可用的 IPv4 网卡。网络变化后可点击刷新。";
                return;
            }

            var n = new Network(profile, localTest ? null : adapter);
            net = n;
            n.Changed = delegate { Ui(n, delegate {
                PaintPeers();
                try { n.SaveDirectory(); }
                catch (Exception ex) { status.Text = "设备登记保存失败 · " + ex.Message; }
            }); };
            n.Error = delegate(string error) { Ui(n, delegate { status.Text = error; }); };
            n.Received = delegate(Packet note, string body) {
                Ui(n, delegate { ReceiveReminder(note.Id, note.Name, body, note.AudienceGroup, note.Time); });
            };
            try
            {
                n.Start();
                directoryFeedback.Text = localTest ? "本机测试 · 点击刷新查看另一测试窗口。"
                    : "点击刷新，可查找当前局域网内运行小助手的设备。";
                PaintPeers();
            }
            catch (Exception ex)
            {
                net = null;
                n.Dispose();
                directoryFeedback.Text = "连接启动失败 · " + ex.Message;
            }
        }

        private void OpenLocalTest()
        {
            foreach (var args in new[] { "--local-test", "--local-test --second" })
                System.Diagnostics.Process.Start(Application.ExecutablePath, args);
        }
    }
}
