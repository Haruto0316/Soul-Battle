using System;
using Unity.Collections;
using Unity.Networking.Transport;
using UnityEngine;
using static Soul.RoomWire;

namespace Soul
{
    public sealed partial class RoomSession
    {
        internal const int SampleRate = 12000, Frame = SampleRate / 50;
        internal enum Mic { Off, Push, Open }
        internal Mic MicrophoneMode;
        internal string VoiceStatus = "";
        internal readonly int[] Volume = new int[Capacity];
        internal readonly bool[] Muted = new bool[Capacity];
        internal readonly int[] Reports = new int[Capacity];
        readonly int[] blocked = new int[Capacity];
        readonly uint[] lastAudio = new uint[Capacity];
        readonly double[] budget = new double[Capacity];
        readonly byte[] incoming = new byte[Frame];
        internal event Action<int, byte[]> AudioFrame;
        uint serial;
        public int Watching { get; private set; } = -1;

        void ResetTeam()
        {
            Watching = -1;
            MicrophoneMode = Mic.Off;
            VoiceStatus = "";
            serial = 0;
            Array.Fill(Volume, 100);
            Array.Clear(Muted, 0, Capacity);
            Array.Clear(Reports, 0, Capacity);
            Array.Clear(blocked, 0, Capacity);
            Array.Clear(lastAudio, 0, Capacity);
            Array.Clear(budget, 0, Capacity);
        }

        internal bool Allies(int a, int b) => match != null && !match.Finished && a != b &&
            a >= 0 && a < Capacity && b >= 0 && b < Capacity && players[a] != null && players[b] != null &&
            match.Team(a) >= 0 && match.Team(a) == match.Team(b);

        internal bool CanWatch(int id) => Allies(Self,id) && local.Body.Out && !players[id].Body.Out &&
            (match.Alive & (1 << id)) != 0;

        internal Trial Spectate(int step = 0)
        {
            if (!local.Body.Out || local.Match == null) { Watching = -1; return null; }
            if (step == 0 && CanWatch(Watching)) return players[Watching];
            int cursor = Watching < 0 ? Self : Watching;
            for (int i = 0; i < Capacity; i++)
            {
                cursor = (cursor + (step < 0 ? -1 : 1) + Capacity) % Capacity;
                if (!CanWatch(cursor)) continue;
                Watching = cursor;
                return players[cursor];
            }
            Watching = -1;
            return null;
        }

        internal bool HasTeammate
        {
            get
            {
                for (int i = 0; i < Capacity; i++)
                    if (CanHear(Self,i)) return true;
                return false;
            }
        }

        internal bool Blocked(int target) => Self >= 0 && (blocked[Self] & (1 << target)) != 0;
        internal bool Reported(int target) => Self >= 0 && (Reports[Self] & (1 << target)) != 0;

        internal void Moderate(int target, bool report)
        {
            if (!Allies(Self,target) || players[target].Cpu || Solo || Reconnecting || (report && Reported(target))) return;
            byte kind = report ? Report : BlockVoice;
            bool on = report || !Blocked(target);
            if (!Host)
            {
                if (driver.BeginSend(reliable, server, out var w) != 0) return;
                w.WriteByte(kind);
                w.WriteInt(match.Seed);
                w.WriteByte((byte)target);
                w.WriteByte((byte)(on ? 1 : 0));
                Send(ref w);
            }
            SetModeration(Self, target, kind, on);
        }

        void SetModeration(int from, int target, byte kind, bool on)
        {
            if (!Allies(from,target) || players[target].Cpu) return;
            int bit = 1 << target;
            if (kind == BlockVoice)
                blocked[from] = on ? blocked[from] | bit : blocked[from] & ~bit;
            else if (kind == Report && on && (Reports[from] & bit) == 0)
            {
                Reports[from] |= bit;
                if (Host) Debug.Log($"TEAM_REPORT round={match.Seed} from={from+1} target={target+1}");
            }
        }

        bool CanHear(int from, int to) => Allies(from,to) && !players[from].Cpu && !players[to].Cpu && (blocked[to] & (1 << from)) == 0 &&
            (blocked[from] & (1 << to)) == 0;

        internal void Transmit(byte[] frame)
        {
            if (!Ready || Solo || Self < 0 || Reconnecting || match == null || match.Finished ||
                frame.Length != Frame || MicrophoneMode == Mic.Off || !HasTeammate) return;
            if (Host) Route(Self, ++serial, frame);
            else SendAudio(server, Self, ++serial, frame);
        }

        void SendAudio(NetworkConnection target, int from, uint number, byte[] frame)
        {
            if (driver.BeginSend(target, out var w) != 0) return;
            w.WriteByte(Voice);
            w.WriteInt(match.Seed);
            w.WriteByte((byte)from);
            w.WriteUInt(number);
            foreach (byte sample in frame) w.WriteByte(sample);
            Send(ref w);
        }

        void ReceiveTeam(byte kind, int seat, ref DataStreamReader data, double now)
        {
            if (match == null || match.Finished || data.Length < 7 || data.ReadInt() != match.Seed) return;
            int from = data.ReadByte();
            if (from >= Capacity) return;
            if (Host && data.Length == 7 && (kind == BlockVoice || kind == Report))
            {
                SetModeration(seat, from, kind, data.ReadByte() == 1);
                return;
            }
            if (kind != Voice || data.Length != 10 + Frame || (Host ? from != seat : !CanHear(from,Self))) return;
            uint number = data.ReadUInt();
            // Accept a short burst after jitter and bound forwarding work per connection.
            if (number <= lastAudio[from] || budget[from] > now + .12) return;
            budget[from] = Math.Max(now, budget[from]) + 1.0/55;
            lastAudio[from] = number;
            for (int i = 0; i < Frame; i++) incoming[i] = data.ReadByte();
            Route(from, number, incoming);
        }

        void Route(int from, uint number, byte[] frame)
        {
            if (Host)
                foreach (var peer in peers)
                    if (CanHear(from,peer.Value.Id)) SendAudio(peer.Key,from,number,frame);
            if (CanHear(from,Self) && !Muted[from] && Volume[from] > 0) AudioFrame?.Invoke(from, frame);
        }
    }
}
