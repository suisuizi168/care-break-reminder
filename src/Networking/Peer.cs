namespace LanBell
{
    internal sealed class Peer
    {
        public string Id, Name, Address;
        public string[] Memberships = new string[0];
        public int Port;
        internal long PresenceTime, Revision;
    }
}
