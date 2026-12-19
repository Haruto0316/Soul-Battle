using System;
using System.Collections.Generic;
using Unity.Networking.Transport;
using UnityEngine;
using static Soul.RoomWire;

namespace Soul
{
    public sealed partial class RoomSession
    {
        public bool Dedicated { get; private set; }
        public bool Reconnecting { get; private set; }
        public int Connected => Host ? peers.Count + (Dedicated ? 0 : 1) : Count;
        internal int Recoveries { get; private set; }
        internal float ResultsSeconds => tuning.resultsSeconds;
        readonly Dictionary<byte, Guid> identities = new();
        readonly Dictionary<Guid, (Seat Seat, double Until)> reserved = new();
        readonly List<Guid> timedOut = new();
        double retryUntil, retryAt;
        string relayProfile;

        bool Admit(NetworkConnection connection, Guid id, byte profile, int layout, int outfit, bool taught, double now)
        {
            if (profiles.TryGetValue(id, out byte locked) && locked != profile) return false;
            if (match != null)
            {
                if (match.Finished) return false;
                // A recovering client may reach us before the old transport times out.
                if (!reserved.TryGetValue(id, out var saved))
                {
                    NetworkConnection stale = default;
                    foreach (var pair in peers)
                        if (identities[pair.Value.Id] == id) { stale = pair.Key; break; }
                    if (!stale.IsCreated || peers[stale].Game.Powers.Layout != layout || peers[stale].Game.Outfit != outfit) return false;
                    Release(stale, now, false);
                    driver.Disconnect(stale);
                    saved = reserved[id];
                }
                if (now >= saved.Until || saved.Seat.Game.Powers.Layout != layout || saved.Seat.Game.Outfit != outfit) return false;
                reserved.Remove(id);
                peers.Add(connection, saved.Seat);
                Recoveries++;
                return true;
            }
            if (Count >= Capacity || identities.ContainsValue(id)) return false;
            byte slot = (byte)(Dedicated ? 0 : 1);
            while (players[slot] != null) slot++;
            profiles[id] = profile;
            identities[slot] = id;
            var seat = new Seat(slot, local.Tune, now, profile);
            seat.Game.Equip(layout);
            seat.Game.Outfit = outfit;
            seat.Game.TutorialDone = taught;
            players[slot] = seat.Game;
            seat.Game.JoinField(players);
            peers.Add(connection, seat);
            Count++;
            return true;
        }

        void Release(NetworkConnection connection, double now, bool intentional)
        {
            if (!peers.Remove(connection, out var seat)) return;
            if (!intentional && match != null && !match.Finished)
            {
                seat.ClearInput();
                seat.Game.Powers.Cancel();
                reserved[identities[seat.Id]] = (seat, now + tuning.reconnectSeconds);
                return;
            }
            Drop(seat);
        }

        void Drop(Seat seat)
        {
            LeagueDeparture(seat.Id);
            identities.Remove(seat.Id);
            players[seat.Id] = null;
            Count--;
        }

        internal void ExpireSeats(double now)
        {
            if (reserved.Count == 0) return;
            timedOut.Clear();
            foreach (var pair in reserved)
                if (now >= pair.Value.Until || match == null || match.Finished)
                {
                    Drop(pair.Value.Seat);
                    timedOut.Add(pair.Key);
                }
            foreach (var id in timedOut) reserved.Remove(id);
        }

        // Only transport state is replaced. Keep the same round, private token and input counters.
        internal void ConnectionLost(double now)
        {
            if (Host || !Ready || match == null || match.Finished)
            {
                Stop("サーバーとの接続が終了しました");
                return;
            }
            if (!Reconnecting) retryUntil = now + tuning.reconnectSeconds;
            Reconnecting = true;
            retryAt = now + .75;
            Status = "試合に再接続しています";
            generation++;
            if (driver.IsCreated)
            {
                driver.Disconnect(server);
                driver.ScheduleUpdate().Complete();
                driver.Dispose();
                driver = default;
            }
        }

        void RetryTransport(double now)
        {
            retryAt = 0;
            lastRoster = now;
            if (Relay) _ = OpenRelay(++generation, relayProfile);
            else
            {
                try { StartDriver(default); }
                catch (Exception) { ConnectionLost(now); }
            }
        }
    }
}
