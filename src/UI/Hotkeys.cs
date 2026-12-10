using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LanBell
{
    internal sealed partial class MainForm
    {
        private readonly Dictionary<int, GroupShortcut> registeredKeys = new Dictionary<int, GroupShortcut>();
        private int nextId = 1;
        private ShortcutDialog shortcutDialog;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr window, int id);

        private bool TryRegister(string value, int id)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            string[] parts = value.Split('+');
            Keys key;
            if (!Enum.TryParse(parts.Last(), out key) || parts.Length < 2) return false;
            uint flags = 0;
            if (parts.Contains("Ctrl")) flags |= 2;
            if (parts.Contains("Alt")) flags |= 1;
            if (parts.Contains("Shift")) flags |= 4;
            const uint noRepeat = 0x4000;
            return flags != 0 && RegisterHotKey(Handle, id, flags | noRepeat, (uint)key);
        }

        private int RegisterBinding(GroupShortcut binding)
        {
            while (registeredKeys.ContainsKey(nextId)) AdvanceId();
            int id = nextId;
            AdvanceId();
            if (!TryRegister(binding.Keys, id)) return 0;
            registeredKeys.Add(id, binding);
            return id;
        }

        private void AdvanceId() { nextId = nextId == 0xBFFF ? 1 : nextId + 1; }

        private void ReleaseKey(int id)
        {
            if (id == 0) return;
            if (IsHandleCreated) UnregisterHotKey(Handle, id);
            registeredKeys.Remove(id);
        }

        private void ReleaseShortcuts()
        {
            foreach (int id in registeredKeys.Keys.ToArray()) ReleaseKey(id);
        }

        private void RegisterInitial()
        {
            foreach (var binding in profile.Data.GroupShortcuts)
                if (RegisterBinding(binding) == 0)
                    ReportStatus("「" + binding.Group + "」的快捷键 " + binding.Keys + " 无法注册。");
        }

        private int RegisteredId(string group)
        {
            return registeredKeys.FirstOrDefault(pair => DeviceGroups.Comparer.Equals(pair.Value.Group, group)).Key;
        }

        private void ConfigureShortcut(string group)
        {
            var binding = profile.Data.GroupShortcuts.FirstOrDefault(b => DeviceGroups.Comparer.Equals(b.Group, group));
            using (var dialog = new ShortcutDialog(binding == null ? "无" : binding.Keys,
                value => SaveShortcut(group, value)))
            {
                shortcutDialog = dialog;
                try { dialog.ShowDialog(this); }
                finally { shortcutDialog = null; }
            }
        }

        private string SaveShortcut(string group, string value)
        {
            var data = profile.Data;
            if (!data.Memberships.Contains(group, DeviceGroups.Comparer)) return "本机已退出该组。";
            var previous = data.GroupShortcuts;
            bool enabled = value != "无";
            var conflict = previous.FirstOrDefault(b => !DeviceGroups.Comparer.Equals(b.Group, group) &&
                string.Equals(b.Keys, value, StringComparison.OrdinalIgnoreCase));
            if (enabled && conflict != null) return "组合键已分配给「" + conflict.Group + "」。";
            int oldId = RegisteredId(group);
            if (oldId != 0 && registeredKeys[oldId].Keys == value) return null;
            int candidate = 0;
            var updated = previous.Where(b => !DeviceGroups.Comparer.Equals(b.Group, group)).ToList();
            if (enabled)
            {
                var binding = new GroupShortcut { Group = group, Keys = value };
                candidate = RegisterBinding(binding);
                if (candidate == 0) return "组合键已被占用或不可用，请换一个。";
                updated.Add(binding);
            }
            data.GroupShortcuts = updated.ToArray();
            try { profile.Save(); }
            catch (Exception ex)
            {
                data.GroupShortcuts = previous;
                ReleaseKey(candidate);
                return "保存失败 · " + ex.Message;
            }
            ReleaseKey(oldId);
#if HOST
            status.Text = "「" + group + "」" + (enabled ? "已设置快捷键 " + value : "已清除快捷键");
#endif
            return null;
        }

        protected override void WndProc(ref Message m)
        {
            GroupShortcut binding;
            if (m.Msg == 0x0312 && registeredKeys != null && registeredKeys.TryGetValue(m.WParam.ToInt32(), out binding))
            {
                if (shortcutDialog == null) SendGroup();
                else if (shortcutDialog.ContainsFocus) shortcutDialog.DisplayShortcut(binding.Keys);
                return;
            }
            base.WndProc(ref m);
        }
    }
}
