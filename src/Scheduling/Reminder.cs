using System;
using System.Collections.Generic;

namespace LanBell
{
    public sealed class Target
    {
        public string Id, Name;
    }

    public sealed class Reminder
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string RoomId;
        public string Message, Mode, State = "待发送";
        public long DueUtc;
        public bool All;
        public string[] Groups;
        public List<Target> Targets = new List<Target>();
    }
}
