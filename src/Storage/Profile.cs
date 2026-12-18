using System.IO;
using System.Linq;
using System.Xml.Serialization;
#if !HOST
using System;
using System.Security.Cryptography;
using System.Text;
#endif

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
                Data.Memberships = DeviceGroups.Normalize((Data.Memberships ?? new string[0]).Concat(new[] { Data.Membership }));
                Data.Membership = null;
                Data.NotifyLocal |= (Data.NotifyLocalGroups ?? new string[0]).Contains(DeviceGroups.BuiltIn);
                Data.NotifyLocalGroups = new string[0];
                if (Data.DefaultReceiveRule == null) Data.DefaultReceiveRule = new ReceiveRule();
                Data.DefaultReceiveRule.SilenceMinutes = System.Math.Max(0, System.Math.Min(30, Data.DefaultReceiveRule.SilenceMinutes));
                var legacy = Data.Memberships.Intersect(Data.NotificationGroups ?? new string[0], DeviceGroups.Comparer).ToArray();
                var bindings = (Data.GroupShortcuts ?? new GroupShortcut[0]).Where(b => b != null &&
                    DeviceGroups.Comparer.Equals(b.Group, DeviceGroups.BuiltIn) && !string.IsNullOrWhiteSpace(b.Keys))
                    .GroupBy(b => b.Group, DeviceGroups.Comparer).Select(g => g.First()).ToList();
                if (bindings.Count == 0 && legacy.Length == 1 && !string.IsNullOrEmpty(Data.Shortcut) && Data.Shortcut != "无")
                    bindings.Add(new GroupShortcut { Group = legacy[0], Keys = Data.Shortcut });
                Data.GroupShortcuts = bindings.ToArray();
                Data.NotificationGroups = new string[0];
                Data.Shortcut = null;
                Data.Memberships = new string[0];
            }
            else
            {
                Data = new Preferences();
                Save();
            }
        }

#if !HOST
        internal string LastInvitation()
        {
            if (string.IsNullOrEmpty(Data.ProtectedInvitation)) return string.Empty;
            try
            {
                byte[] encrypted = Convert.FromBase64String(Data.ProtectedInvitation);
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser));
            }
            catch (FormatException) { return string.Empty; }
            catch (CryptographicException) { return string.Empty; }
        }

        internal void SaveInvitation(string invitation)
        {
            if (invitation == null && Data.ProtectedInvitation == null) return;
            Data.ProtectedInvitation = invitation == null ? null : Convert.ToBase64String(
                ProtectedData.Protect(Encoding.UTF8.GetBytes(invitation), null, DataProtectionScope.CurrentUser));
            Save();
        }
#endif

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
