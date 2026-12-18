using System;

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
        public bool DoNotDisturb, NotifyLocal;
        internal bool Joined { get { return Array.IndexOf(Memberships, DeviceGroups.BuiltIn) >= 0; } }
        public bool ShouldSerializeNotifyLocalGroups() { return false; }
        public long LastAlertUtcTicks;
#if HOST
        private int roomCapacity = 8;
        internal const int MaxRoomCapacity = 64;
        public int RoomCapacity
        {
            get { return roomCapacity; }
            set { roomCapacity = Math.Max(1, Math.Min(MaxRoomCapacity, value)); }
        }

        public string LastReminderSenderId;
        public long LastReminderSentUtc;
#else
        public string ProtectedInvitation;
#endif
        public WindowCloseAction CloseAction = WindowCloseAction.Ask;
        public ReceiveRule DefaultReceiveRule = new ReceiveRule();

        public string Shortcut;
        public bool ShouldSerializeShortcut() { return false; }
        public bool ShouldSerializeNotificationGroups() { return false; }
        public GroupShortcut[] GroupShortcuts = new GroupShortcut[0];
    }

    public sealed class ReceiveRule
    {
        public bool LaunchProgram, LaunchBrowser;
        internal bool OpensWindow { get { return LaunchProgram || LaunchBrowser; } }
        public int SilenceMinutes = 0;
        public string ProgramPath, DisplayId, DisplayLabel;
        public string BrowserUrl = "https://www.baidu.com/";

        internal ReceiveRule Copy() { return (ReceiveRule)MemberwiseClone(); }
    }

    public sealed class GroupShortcut { public string Group, Keys; }

}
