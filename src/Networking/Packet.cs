namespace LanBell
{
    internal sealed class Packet
    {
        public string App="LanBell/1", Kind, Id, Name, Token, To, Body, AudienceGroup, CareText;
        public string[] Memberships;
        public int Port;
        public bool ReplyToSource, ConfirmDiscovery;
        public long Time;
    }
}
