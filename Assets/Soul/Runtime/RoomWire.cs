using System;
using Unity.Collections;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Soul.PlayMode")]

namespace Soul
{
    // One complete roster fits a single datagram, even at 12 participants.
    static class RoomWire
    {
        public const int Capacity = 12;
        public const byte Hello = 1, Control = 2, Roster = 3, Refused = 4, Leave = 5, Voice = 6, BlockVoice = 7, Report = 8;
        public const uint Protocol = 0x534f550e;
        public const int PoseBytes = 91, ControlBytes = 34, HeaderBytes = 8 + 14 + 19 + 8 * District.DamageWords;

        // Only the shooter needs exact contacts. Both hands travel in the same
        // snapshot as their shot serials, so reordered packets cannot mix shots.
        public static void WriteHits(ref DataStreamWriter w, AbilityRun powers)
        {
            foreach (var hand in powers.Hands)
            {
                V p = hand.Hit == ImpactKind.None ? default : hand.HitPoint;
                w.WriteByte((byte)hand.Hit);
                w.WriteShort((short)Math.Round(p.X*100));
                w.WriteShort((short)Math.Round(p.Y*100));
                w.WriteShort((short)Math.Round(p.Z*100));
            }
        }

        public static bool ReadHits(ref DataStreamReader r, AbilityRun powers)
        {
            foreach (var hand in powers.Hands)
            {
                byte kind = r.ReadByte();
                V point = new V(r.ReadShort()*.01,r.ReadShort()*.01,r.ReadShort()*.01);
                if (kind > (byte)ImpactKind.Structure || point.Length > 200) return false;
                hand.Hit = (ImpactKind)kind;
                hand.HitPoint = point;
            }
            return true;
        }

        public static void WriteMatch(ref DataStreamWriter w, CityMatch match)
        {
            w.WriteInt(match?.Seed ?? 0);
            w.WriteInt(match?.Plan ?? -1);
            w.WriteUShort((ushort)(match?.Participants ?? 0));
            w.WriteUShort((ushort)(match?.Remaining ?? 0));
            w.WriteUShort((ushort)(match?.Alive ?? 0));
            for (int i = 0; i < District.DamageWords; i++) w.WriteULong(match?.Broken[i] ?? 0);
            w.WriteByte((byte)(match?.Finished == true ? 1 : 0));
            for (int i = 0; i < 4; i++) w.WriteByte((byte)(match?.Kills[i] ?? 0));
        }

        public static bool ReadMatch(ref DataStreamReader r, ref CityMatch match, int self)
        {
            int seed = r.ReadInt(), plan = r.ReadInt(), participants = r.ReadUShort(), ticks = r.ReadUShort(), alive = r.ReadUShort();
            var broken = new ulong[District.DamageWords];
            for (int i = 0; i < broken.Length; i++) broken[i] = r.ReadULong();
            int done = r.ReadByte();
            if (seed == 0)
            {
                r.ReadInt();
                match = null;
                return true;
            }
            if (seed < 0 || done > 1 || participants >= 4096 || (participants & (participants - 1)) == 0 ||
                (participants & (1 << self)) == 0) return false;
            if (!CityMatch.ValidPlan(participants,plan)) return false;
            if (match == null || seed != match.Seed) match = new CityMatch(seed, participants,plan);
            if (match.Plan != plan) return false;
            if (match.Participants != participants || !match.Apply(ticks, alive, broken, done == 1)) return false;
            for (int i = 0; i < 4; i++) match.Kills[i] = r.ReadByte();
            return true;
        }

        public static bool ValidCode(string code)
        {
            if (code == null || code.Length < 4 || code.Length > 12) return false;
            foreach (char c in code)
                if (!(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9')) return false;
            return true;
        }

        public static void WriteHello(ref DataStreamWriter w, string code, Guid session, byte profile, int layout, int round, int outfit, bool tutorialDone)
        {
            w.WriteByte(Hello);
            w.WriteUInt(Protocol);
            w.WriteInt(round);
            foreach (byte value in session.ToByteArray()) w.WriteByte(value);
            w.WriteByte(profile);
            w.WriteInt(layout);
            w.WriteUShort((ushort)(outfit | (tutorialDone ? 0x8000 : 0)));
            foreach (char c in code) w.WriteByte((byte)c);
        }

        public static bool Accept(ref DataStreamReader r, string code, int round, out Guid session, out byte profile, out int layout, out int outfit, out bool tutorialDone)
        {
            outfit = layout = 0;
            tutorialDone = false;
            session = default;
            profile = 0;
            if (r.Length != 32 + code.Length || r.ReadUInt() != Protocol || r.ReadInt() != round) return false;
            byte[] token = new byte[16];
            for (int i = 0; i < token.Length; i++) token[i] = r.ReadByte();
            session = new Guid(token);
            if (session == Guid.Empty) return false;
            profile = r.ReadByte();
            layout = r.ReadInt();
            ushort style = r.ReadUShort();
            tutorialDone = (style & 0x8000) != 0;
            outfit = style & 0x7fff;
            if (!Costume.Valid(outfit)) return false;
            if (profile == 0 || profile > Aptitude.Patterns || !Loadout.Valid(layout)) return false;
            foreach (char c in code) if (r.ReadByte() != c) return false;
            return true;
        }

        // Duplicated input packets repeat the same edge counters, never a second jump.
        public static void WriteControl(ref DataStreamWriter w, uint sequence, InputFrame input,
            Motor player, byte jump, byte reset, float aspect, byte[] actions, int round = 0, byte order = 0, bool fill = false)
        {
            w.WriteByte(Control);
            w.WriteUInt(sequence);
            w.WriteInt(round);
            w.WriteByte((byte)(input.Side + 1));
            w.WriteByte((byte)(input.Forward + 1));
            w.WriteByte((byte)((input.Dash ? 1 : 0) | (input.Crouch ? 2 : 0) | order << 2 | (fill ? 16 : 0)));
            w.WriteByte(jump);
            w.WriteByte(reset);
            w.WriteFloat((float)player.Yaw);
            w.WriteFloat((float)player.Pitch);
            w.WriteFloat(aspect);
            w.WriteByte((byte)(input.Held | (input.Cancel ? 4 : 0) | (input.ToggleZoom ? 8 : 0)));
            for (int i = 0; i < 7; i++) w.WriteByte(actions[i]);
        }

        public sealed class Seat
        {
            public readonly Trial Game;
            public readonly byte Id;
            public double Received;
            InputFrame held;
            uint sequence;
            byte lastJump, lastReset;
            readonly byte[] counters = new byte[7];

            public Seat(byte id, Tuning tune, double now, byte profile)
            {
                Id = id;
                Received = now;
                // Start the first guests beside the host, visible to each other.
                int column = id % 5;
                int lane = (column + 1) / 2 * (column % 2 == 0 ? 1 : -1);
                Game = new Trial(tune, new Controls(), new V(lane * 1.25, 0, -(id / 5) * 1.6), profile);
            }

            public void Receive(ref DataStreamReader r, double now)
            {
                if (r.Length != ControlBytes) return;
                uint next = r.ReadUInt();
                if (r.ReadInt() != (Game.Match?.Seed ?? 0)) return;
                int side = r.ReadByte() - 1, forward = r.ReadByte() - 1;
                byte flags = r.ReadByte(), jump = r.ReadByte(), reset = r.ReadByte();
                float yaw = r.ReadFloat(), pitch = r.ReadFloat();
                float aspect = r.ReadFloat();
                byte buttons = r.ReadByte();
                if (next <= sequence || side > 1 || forward > 1 || flags > 31 || (flags & 12)==12 || buttons > 15 || !(aspect >= .1f && aspect <= 10) ||
                    !(Math.Abs(yaw) <= 6.29f && Math.Abs(pitch) <= 1.26f)) return;
                sequence = next;
                Received = now;
                Game.Order = (byte)((flags>>2)&3);
                Game.Fill = Game.Match==null && (flags&16)!=0;
                if (lastReset != reset && Game.Match == null) { Game.Reset(); held = default; }
                byte edges = held.Actions;
                for (int i = 0; i < 7; i++)
                {
                    byte count = r.ReadByte();
                    // Recover all adjustments between packets, including byte wraparound.
                    if (i == 5) held.RightClicks += unchecked((byte)(count - counters[i]));
                    if (counters[i] != count) edges |= (byte)(1 << i);
                    counters[i] = count;
                }
                held = new InputFrame { Side = side, Forward = forward, Dash = (flags & 1) != 0,
                    RightClicks = held.RightClicks, ToggleZoom = (buttons & 8) != 0,
                    Actions = edges, Held = (byte)(buttons & 3), Cancel = (buttons & 4) != 0,
                    Crouch = (flags & 2) != 0, Jump = held.Jump || lastJump != jump };
                lastJump = jump;
                lastReset = reset;
                Game.Player.Aim(yaw, pitch);
                Game.Aspect = aspect;
            }

            public void ClearInput() => held = default;

            public void Tick(double now, double inputTimeout)
            {
                if (now - Received > inputTimeout) held = new InputFrame { Cancel = true };
                Game.Advance(Motor.Step, held);
                held.Jump = false;
                held.Actions = 0;
                held.RightClicks = 0;
            }
        }

        static void WriteVector(ref DataStreamWriter w, V p)
        {
            w.WriteFloat((float)p.X);
            w.WriteFloat((float)p.Y);
            w.WriteFloat((float)p.Z);
        }

        static V ReadVector(ref DataStreamReader r) => new V(r.ReadFloat(), r.ReadFloat(), r.ReadFloat());

        public static void WritePose(ref DataStreamWriter w, int id, Trial trial)
        {
            var p = trial.Player;
            w.WriteByte((byte)id);
            w.WriteByte(trial.Profile.Code);
            PowerWire.Write(ref w, trial.Powers);
            w.WriteFloat((float)trial.Aspect);
            w.WriteUShort((ushort)trial.Body.Remaining);
            for (int i = 0; i < 3; i++) w.WriteUShort((ushort)trial.Body.Integrity((Module)i));
            WriteVector(ref w, p.Position);
            WriteVector(ref w, p.Velocity);
            w.WriteFloat((float)p.Yaw);
            w.WriteFloat((float)p.Pitch);
            // Only the phase of the gait is visible. Reuse two bytes for appearance.
            w.WriteUShort((ushort)((p.Stride % (2*Math.PI)) * (65536/(2*Math.PI))));
            w.WriteUShort((ushort)(trial.Outfit | (trial.Fill ? 0x8000 : 0)));
            w.WriteByte((byte)((p.Grounded ? 1 : 0) | (p.Low ? 2 : 0) | (p.Running ? 4 : 0) | (trial.Stage << 3) |
                (trial.Cpu ? 32 : 0) | (trial.Order << 6)));
            w.WriteFloat((float)trial.Time);
        }

        public static bool ReadPose(ref DataStreamReader r, Trial trial, bool own)
        {
            if (!PowerWire.Read(ref r, trial.Powers)) return false;
            float aspect = r.ReadFloat();
            if (!(aspect >= .1f && aspect <= 10) ||
                !trial.Body.ApplySnapshot(r.ReadUShort(), r.ReadUShort(), r.ReadUShort(), r.ReadUShort())) return false;
            if (!own) trial.Aspect = aspect;
            V position = ReadVector(ref r), velocity = ReadVector(ref r);
            float yaw = r.ReadFloat(), pitch = r.ReadFloat();
            double stride = r.ReadUShort() * (2*Math.PI/65536);
            int style = r.ReadUShort(), outfit = style & 0x7fff;
            if (!own) trial.Fill = (style & 0x8000)!=0;
            if (!Costume.Valid(outfit) || (own && outfit != trial.Outfit)) return false;
            trial.Outfit = outfit;
            byte flags = r.ReadByte();
            int stage = (flags >> 3)&3;
            trial.Cpu = (flags & 32)!=0;
            if (!own) trial.Order = (byte)(flags>>6);
            float time = r.ReadFloat();
            if (!(position.Length < 105 && velocity.Length < 120 && Math.Abs(yaw) <= 6.29f &&
                Math.Abs(pitch) < 2 && time >= 0 && time < 1e8f) ||
                (flags>>6)==3 || (own && trial.Cpu)) return false;
            if (!own) trial.Player.Aim(yaw, pitch);
            trial.Player.ApplyPose(position, velocity, stride, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0);
            trial.ApplyProgress(stage, time);
            return true;
        }
    }
}
