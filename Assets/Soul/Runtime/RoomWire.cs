using System;
using Unity.Collections;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Soul.PlayMode")]

namespace Soul
{
    // One complete roster fits a single datagram, even at 12 participants.
    static class RoomWire
    {
        public const int Capacity = 12;
        public const byte Hello = 1, Control = 2, Roster = 3, Refused = 4;
        public const uint Protocol = 0x534f5502;
        public const int PoseBytes = 43;

        public static bool ValidCode(string code)
        {
            if (code == null || code.Length < 4 || code.Length > 12) return false;
            foreach (char c in code)
                if (!(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9')) return false;
            return true;
        }

        public static void WriteHello(ref DataStreamWriter w, string code)
        {
            w.WriteByte(Hello);
            w.WriteUInt(Protocol);
            foreach (char c in code) w.WriteByte((byte)c);
        }

        public static bool Accept(ref DataStreamReader r, string code)
        {
            if (r.Length != 5 + code.Length || r.ReadUInt() != Protocol) return false;
            foreach (char c in code) if (r.ReadByte() != c) return false;
            return true;
        }

        // Duplicated input packets repeat the same edge counters, never a second jump.
        public static void WriteControl(ref DataStreamWriter w, uint sequence, InputFrame input,
            Motor player, byte jump, byte reset)
        {
            w.WriteByte(Control);
            w.WriteUInt(sequence);
            w.WriteByte((byte)(input.Side + 1));
            w.WriteByte((byte)(input.Forward + 1));
            w.WriteByte((byte)((input.Dash ? 1 : 0) | (input.Crouch ? 2 : 0)));
            w.WriteByte(jump);
            w.WriteByte(reset);
            w.WriteFloat((float)player.Yaw);
            w.WriteFloat((float)player.Pitch);
        }

        public sealed class Seat
        {
            public readonly Trial Game;
            public readonly byte Id;
            public double Received;
            InputFrame held;
            uint sequence;
            byte lastJump, lastReset;

            public Seat(byte id, Tuning tune, double now)
            {
                Id = id;
                Received = now;
                // Start the first guests beside the host, visible to each other.
                int column = id % 5;
                int lane = (column + 1) / 2 * (column % 2 == 0 ? 1 : -1);
                Game = new Trial(tune, new Controls(), new V(lane * 1.25, 0, -(id / 5) * 1.6));
            }

            public void Receive(ref DataStreamReader r, double now)
            {
                if (r.Length != 18) return;
                uint next = r.ReadUInt();
                int side = r.ReadByte() - 1, forward = r.ReadByte() - 1;
                byte flags = r.ReadByte(), jump = r.ReadByte(), reset = r.ReadByte();
                float yaw = r.ReadFloat(), pitch = r.ReadFloat();
                if (next <= sequence || side > 1 || forward > 1 || flags > 3 ||
                    !(Math.Abs(yaw) <= 6.29f && Math.Abs(pitch) <= 1.26f)) return;
                sequence = next;
                Received = now;
                if (lastReset != reset) Game.Reset();
                held = new InputFrame { Side = side, Forward = forward, Dash = (flags & 1) != 0,
                    Crouch = (flags & 2) != 0, Jump = held.Jump || lastJump != jump };
                lastJump = jump;
                lastReset = reset;
                Game.Player.Aim(yaw, pitch);
            }

            public void Tick(double now, double inputTimeout)
            {
                if (now - Received > inputTimeout) held = default;
                Game.Advance(Motor.Step, held);
                held.Jump = false;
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
            WriteVector(ref w, p.Position);
            WriteVector(ref w, p.Velocity);
            w.WriteFloat((float)p.Yaw);
            w.WriteFloat((float)p.Pitch);
            w.WriteFloat((float)p.Stride);
            w.WriteByte((byte)((p.Grounded ? 1 : 0) | (p.Low ? 2 : 0) | (p.Running ? 4 : 0)));
            w.WriteByte((byte)trial.Stage);
            w.WriteFloat((float)trial.Time);
        }

        public static bool ReadPose(ref DataStreamReader r, Trial trial, bool own)
        {
            V position = ReadVector(ref r), velocity = ReadVector(ref r);
            float yaw = r.ReadFloat(), pitch = r.ReadFloat(), stride = r.ReadFloat();
            byte flags = r.ReadByte(), stage = r.ReadByte();
            float time = r.ReadFloat();
            if (!(position.Length < 100 && velocity.Length < 120 && Math.Abs(yaw) <= 6.29f &&
                Math.Abs(pitch) < 2 && stride >= 0 && stride < 1e9f && time >= 0 && time < 1e8f) ||
                stage > 3 || flags > 7) return false;
            if (!own) trial.Player.Aim(yaw, pitch);
            trial.Player.ApplyPose(position, velocity, stride, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0);
            trial.ApplyProgress(stage, time);
            return true;
        }
    }
}
