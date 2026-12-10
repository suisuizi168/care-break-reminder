using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace LanBell
{
    internal sealed class Profile
    {
        internal readonly string Root, Folder;
        internal Preferences Data;

        internal Profile(string root, string slot)
        {
            Root = root;
            Folder = Path.Combine(root, slot);
            Directory.CreateDirectory(Folder);
            var path = Path.Combine(Folder, "settings.xml");
            if (File.Exists(path))
            {
                using (var file = File.OpenRead(path))
                    Data = (Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(file);
                if (string.IsNullOrWhiteSpace(Data.Name)) Data.Name = Preferences.NewDeviceName();
                Data.Memberships = DeviceGroups.Normalize((Data.Memberships ?? new string[0]).Concat(new[] { Data.Membership }));
                Data.Membership = null;
                Data.NotifyLocal |= (Data.NotifyLocalGroups ?? new string[0]).Contains(DeviceGroups.BuiltIn);
                Data.NotifyLocalGroups = new string[0];
                if (Data.DefaultReceiveRule == null) Data.DefaultReceiveRule = new ReceiveRule();
                foreach (var job in Data.Jobs.Where(j => j.State == "待发送" &&
                    (j.Groups == null || !j.Groups.Contains(DeviceGroups.BuiltIn))))
                    job.State = "已停用 · 旧计划";
                Data.DefaultReceiveRule.SilenceMinutes = System.Math.Max(0, System.Math.Min(30, Data.DefaultReceiveRule.SilenceMinutes));
                foreach (var job in Data.Jobs.Where(j => j.State == "待发送" && !CareMessages.Contains(j.Message)))
                    job.Message = CareMessages.Pick();
                var legacy = Data.Memberships.Intersect(Data.NotificationGroups ?? new string[0], DeviceGroups.Comparer).ToArray();
                var bindings = (Data.GroupShortcuts ?? new GroupShortcut[0]).Where(b => b != null &&
                    DeviceGroups.Comparer.Equals(b.Group, DeviceGroups.BuiltIn) && !string.IsNullOrWhiteSpace(b.Keys))
                    .GroupBy(b => b.Group, DeviceGroups.Comparer).Select(g => g.First()).ToList();
                if (bindings.Count == 0 && legacy.Length == 1 && !string.IsNullOrEmpty(Data.Shortcut) && Data.Shortcut != "无")
                    bindings.Add(new GroupShortcut { Group = legacy[0], Keys = Data.Shortcut });
                Data.GroupShortcuts = bindings.ToArray();
                Data.NotificationGroups = new string[0];
                foreach (var job in Data.Jobs.Where(j => j.State == "待发送" && string.IsNullOrEmpty(j.RoomId)))
                    job.State = "已停用 · 旧计划未绑定组";
                Data.Shortcut = null;
                Data.Memberships = new string[0];
            }
            else
            {
                Data = new Preferences();
                Save();
            }
        }

        internal void Save()
        {
            var path = Path.Combine(Folder, "settings.xml");
            var temp = path + ".tmp";
            using (var file = File.Create(temp))
            {
                new XmlSerializer(typeof(Preferences)).Serialize(file, Data);
                file.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
