using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace LanBell
{
    internal sealed partial class Network
    {
        private readonly object directoryLock = new object();
        private readonly Dictionary<string, long> departures = new Dictionary<string, long>();
        private bool directoryStarted;
        private long presenceRevision, groupStartRevision;

        internal bool IsCurrentMember(Peer peer)
        {
            return (!Lan || peer.Revision > groupStartRevision) && peer.Memberships.Contains(DeviceGroups.BuiltIn);
        }

        internal void RestoreDirectory()
        {
            foreach (var c in profile.Data.Contacts ?? new List<KnownPeer>())
            {
                Guid id;
                IPAddress address;
                if (c == null || c.Scope != adapter.Scope || c.Id == profile.Data.Id ||
                    !Guid.TryParseExact(c.Id, "N", out id) || !IPAddress.TryParse(c.Address, out address) ||
                    !adapter.Contains(address) || address.Equals(adapter.Address)) continue;
                Peers[c.Id] = new Peer { Id = c.Id, Name = c.Name, Address = address.ToString(),
                    Memberships = DeviceGroups.Normalize(c.Memberships), Port = MessagePort };
            }
        }

        internal void SaveDirectory()
        {
            if (!Lan || stopped) return;
            var old = profile.Data.Contacts ?? new List<KnownPeer>();
            var saved = old.Where(c => c != null && c.Scope == adapter.Scope).OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
            Peer[] peers;
            lock (directoryLock) peers = Peers.Values.OrderBy(p => p.Id, StringComparer.Ordinal).ToArray();
            if (saved.Length == peers.Length && saved.Zip(peers, (c, p) =>
                c.Id == p.Id && c.Address == p.Address && c.Name == p.Name &&
                (c.Memberships ?? new string[0]).SequenceEqual(p.Memberships)).All(same => same)) return;
            var updated = old.Where(c => c != null && c.Scope != adapter.Scope).ToList();
            updated.AddRange(peers.Select(p => new KnownPeer { Id = p.Id, Name = p.Name, Address = p.Address,
                Scope = adapter.Scope, Memberships = p.Memberships }));
            profile.Data.Contacts = updated;
            try { profile.Save(); }
            catch { profile.Data.Contacts = old; throw; }
        }

        private bool RecordPresence(Packet packet, IPAddress address)
        {
            string ip = address.ToString();
            lock (directoryLock)
            {
                if (stopped) return false;
                long cutoff = DateTime.UtcNow.AddMinutes(-5).Ticks;
                foreach (string id in departures.Where(d => d.Value < cutoff).Select(d => d.Key).ToArray())
                    departures.Remove(id);
                long exitTime;
                Peer current;
                Peers.TryGetValue(packet.Id, out current);
                if ((departures.TryGetValue(packet.Id, out exitTime) && packet.Time <= exitTime) ||
                    (current != null && packet.Time < current.PresenceTime)) return false;
                if (packet.Kind == "bye")
                {
                    if (current != null && current.Address != ip) return false;
                    departures[packet.Id] = packet.Time;
                    return Peers.TryRemove(packet.Id, out current);
                }
                foreach (var other in Peers.Values.Where(p => p.Address == ip && p.Id != packet.Id))
                {
                    Peer removed;
                    Peers.TryRemove(other.Id, out removed);
                }
                Peers[packet.Id] = new Peer { Id = packet.Id, Name = packet.Name, Address = ip,
                    Port = packet.Port, Memberships = packet.Memberships, PresenceTime = packet.Time, Revision = ++presenceRevision };
                return true;
            }
        }

        internal void AnnounceMembership()
        {
            if (stopped) return;
            if (!Lan) { Refresh(); return; }
            try
            {
                if (profile.Data.Joined)
                {
                    lock (directoryLock) groupStartRevision = presenceRevision;
                    RefreshDirectory(true);
                }
                else BroadcastStatus("here");
            }
            catch (SocketException ex)
            {
                if (Error != null) Error("组状态通告失败 · " + ex.Message);
            }
        }

        private void BroadcastStatus(string kind)
        {
            var bytes = codec.Encode(NewPacket(kind));
            outgoing.Send(bytes, bytes.Length, DiscoveryEndpoint(adapter.Broadcast));
        }

        internal void AnnounceToContacts()
        {
            if (Lan && !stopped && profile.Data.Joined) SendToContacts("here");
        }

        private void SendToContacts(string kind)
        {
            var bytes = codec.Encode(NewPacket(kind));
            foreach (var peer in Peers.Values.Where(p => p.PresenceTime > 0))
            {
                try { outgoing.Send(bytes, bytes.Length, DiscoveryEndpoint(IPAddress.Parse(peer.Address))); }
                catch (SocketException ex) { if (Error != null) Error("状态通告发送失败 · " + ex.Message); }
            }
        }
    }
}
