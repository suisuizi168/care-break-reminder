using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace LanBell
{
    public enum WindowCloseAction { Ask, MinimizeToTray, Exit }

    public sealed class Preferences
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Membership;
        public string[] Memberships = new string[0];
        public string[] NotifyLocalGroups = new string[0];
        public string[] NotificationGroups = new string[0];
        public string Name = NewDeviceName();
        public string AdapterAddress = "", AdapterId;
        public bool DoNotDisturb, NotifyLocal, WelcomeAcknowledged;
        internal bool Joined { get { return Array.IndexOf(Memberships, DeviceGroups.BuiltIn) >= 0; } }
        public bool ShouldSerializeNotifyLocalGroups() { return false; }
        public long LastAlertUtcTicks;
        public string LastReminderSenderId;
        public long LastReminderSentUtc;
        public WindowCloseAction CloseAction = WindowCloseAction.Ask;
        public ReceiveRule DefaultReceiveRule = new ReceiveRule();

        internal static string NewDeviceName()
        {
            var bytes = new byte[8];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            var letters = new char[8];
            for (int i = 0; i < letters.Length; i++) letters[i] = (char)('A' + bytes[i] % 26);
            return new string(letters);
        }
        public string Shortcut;
        public bool ShouldSerializeShortcut() { return false; }
        public bool ShouldSerializeNotificationGroups() { return false; }
        public GroupShortcut[] GroupShortcuts = new GroupShortcut[0];
        public List<Reminder> Jobs = new List<Reminder>();
        public List<KnownPeer> Contacts = new List<KnownPeer>();
    }

    public sealed class ReceiveRule
    {
        public bool LaunchProgram, LaunchBrowser, Maximize;
        internal bool OpensWindow { get { return LaunchProgram || LaunchBrowser; } }
        public int SilenceMinutes = 3;
        public string ProgramPath, DisplayId, DisplayLabel;
        public string BrowserUrl = "https://www.baidu.com/";

        internal ReceiveRule Copy() { return (ReceiveRule)MemberwiseClone(); }
    }

    public sealed class GroupShortcut { public string Group, Keys; }

    public sealed class KnownPeer
    {
        public string Id, Address, Name, Scope;
        public string[] Memberships = new string[0];
    }
}
