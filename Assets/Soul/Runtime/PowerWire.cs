using System;
using Unity.Collections;

namespace Soul
{
    // A 36-byte snapshot per player keeps the 12-seat roster within a single datagram.
    static class PowerWire
    {
        public static void Write(ref DataStreamWriter w, AbilityRun a)
        {
            w.WriteInt(a.Layout);
            w.WriteByte((byte)(a.Hands[0].Selected | a.Hands[1].Selected << 2 | a.Focus << 4 |
                a.OutputStep << 5 | (a.Zoomed ? 128 : 0)));
            foreach (var s in a.Slots)
            {
                w.WriteByte((byte)s.Amount);
                w.WriteByte((byte)((int)Math.Ceiling(s.Wait * 10) | (s.Reloading ? 128 : 0)));
            }
            foreach (var h in a.Hands)
            {
                w.WriteByte(h.Serial);
                w.WriteByte((byte)((int)h.Last | h.Power << 3 | (h.Wide ? 32 : 0) | (h.Barrier.Size.X > 1 ? 64 : 0)));
                w.WriteUShort((ushort)(h.Distance * 100));
                w.WriteShort((short)Math.Round(h.Barrier.Center.X * 100));
                w.WriteShort((short)Math.Round(h.Barrier.Center.Z * 100));
            }
            w.WriteUShort((ushort)a.Score);
            w.WriteByte((byte)((a.Hits << 4) | (a.NoticeTime > 0 ? a.Notice : 0)));
        }

        // The room checks the layout before assigning a seat.
        public static bool Read(ref DataStreamReader r, AbilityRun a)
        {
            int selection = r.ReadByte();
            if ((selection & 3) > 2 || ((selection >> 2) & 3) > 2) return false;
            a.Hands[0].Selected = selection & 3;
            a.Hands[1].Selected = (selection >> 2) & 3;
            a.Focus = (selection >> 4) & 1;
            a.OutputStep = (selection >> 5) & 3;
            a.Zoomed = (selection & 128) != 0;
            if ((a.OutputStep > 0 && !a.DualOrb) || (a.Zoomed && !a.Scoped)) return false;
            foreach (var s in a.Slots)
            {
                int amount = r.ReadByte(), state = r.ReadByte();
                if (amount > Math.Max(s.Def.Durability, s.Def.Capacity) ||
                    (state >= 128 && s.Def.Capacity == 0)) return false;
                s.Amount = amount;
                s.Wait = (state & 127) / 10.0;
                s.Reloading = state >= 128;
            }
            foreach (var h in a.Hands)
            {
                h.Serial = r.ReadByte();
                int mode = r.ReadByte();
                if (mode >= 128 || (mode & 7) == 7) return false;
                h.Last = (Ability)(mode & 7);
                h.Power = (mode >> 3) & 3;
                h.Wide = (mode & 32) != 0;
                h.Distance = r.ReadUShort() / 100.0;
                double x = r.ReadShort() / 100.0, z = r.ReadShort() / 100.0;
                if (Math.Abs(x) > District.Edge || Math.Abs(z) > District.Edge || h.Distance > 91) return false;
                h.Barrier = AbilityRun.Wall(new V(x, 1.2, z), (mode & 64) != 0);
            }
            a.Score = r.ReadUShort();
            int feedback = r.ReadByte();
            a.Hits = feedback >> 4;
            a.Notice = (byte)(feedback & 15);
            a.NoticeTime = a.Notice == 0 ? 0 : 1;
            return a.Hits <= 2 && a.Notice <= 10 && a.Notice != 6 && a.Notice != 9;
        }
    }
}
