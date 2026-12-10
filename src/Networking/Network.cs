using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace LanBell
{
    internal enum RoomState { Joining, Hosting, Connected, Reconnecting, Ended }

    internal sealed partial class Network : IDisposable
    {
        private readonly Profile profile;
        private readonly HashSet<TcpClient> handshakes = new HashSet<TcpClient>();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private bool closing;
        private RoomInvite invite;

        internal RoomState State { get; private set; }
        internal bool Online { get { return !closing && (State == RoomState.Hosting || State == RoomState.Connected); } }
        internal string RoomId { get { return invite == null ? null : invite.Room; } }
        internal Action Changed;
        internal Action<string> Ended;
        internal Action<string,string,long> Received;
        private string SelfId { get { return profile.Data.Id; } }

        internal Network(Profile profile)
        {
            this.profile = profile;
            State = RoomState.Joining;
        }

        private async void Heartbeat()
        {
            while (!closing)
            {
                await Task.Delay(8000);
                if (closing) return;
                var links = Links;
                foreach (var link in links.Where(l => l != null && !l.Closed))
                {
                    if (link.Idle.ElapsedMilliseconds > 25000) link.Dispose();
                    else link.Post(new RoomMessage { Kind="ping" });
                }
            }
        }

        private void NotifyChanged() { if (Changed != null) Changed(); }

        internal async Task Leave()
        {
            if (closing) return;
            closing = true;
            var links = Links;
            var farewell = new RoomMessage { Kind=Farewell };
            try { await Task.WhenAll(links.Where(l => l != null && !l.Closed).Select(l => l.Send(farewell))); }
            catch (Exception) { }
            finally { Dispose(); }
        }

        private void End(string reason) { Dispose(); if (Ended != null) Ended(reason); }

        public void Dispose()
        {
            closing = true; State = RoomState.Ended;
            foreach (var socket in handshakes.ToArray()) socket.Close();
            CloseConnections();
        }
    }
}
