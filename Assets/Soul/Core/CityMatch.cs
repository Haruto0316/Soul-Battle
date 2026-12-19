using System;
using System.Collections.Generic;

namespace Soul
{
    public sealed class CityMatch
    {
        public const int Duration = 300 * 120;
        public readonly int Seed, Participants, Teams;
        public readonly int[] Kills = new int[4];
        readonly int[] team = new int[12];
        readonly V[] starts = new V[12];
        public int Remaining { get; private set; }
        public int Alive { get; private set; }
        public bool Finished { get; private set; }
        public readonly ulong[] Broken = new ulong[District.DamageWords];
        public int Revision { get; private set; }
        readonly Dictionary<int, Block[]> nearby = new Dictionary<int, Block[]>();
        public Block[] Solids { get; private set; }
        public int Team(int seat) { return team[seat]; }
        public V Spawn(int seat) { return starts[seat]; }

        // Two bits per seat. A negative plan keeps the ordinary rotating assignment.
        public readonly int Plan;
        public CityMatch(int seed, int participants, int plan = -1)
        {
            int count = 0;
            for (int i = 0; i < 12; i++) if ((participants & (1 << i)) != 0) count++;
            if (seed <= 0 || count < 2 || participants < 0 || participants >= 4096)
                throw new ArgumentException("Invalid city match");
            if (!ValidPlan(participants,plan)) throw new ArgumentException("Invalid team plan");
            Plan = plan;
            Seed = seed;
            Participants = Alive = participants;
            Teams = Math.Max(2, (count+2)/3);
            Remaining = Duration;
            var options = new List<V>(District.Starts);
            if (options.Count < count) throw new InvalidOperationException("Insufficient clear spawns");
            var random = new Random(seed);
            int assigned = 0;
            for (int i = 0; i < 12; i++)
            {
                team[i] = -1;
                if ((participants & (1 << i)) == 0) continue;
                team[i] = plan < 0 ? assigned++ % Teams : (plan >> (2*i)) & 3;
                int index = random.Next(options.Count);
                starts[i] = options[index];
                options.RemoveAt(index);
            }
            Rebuild();
        }

        public static bool ValidPlan(int participants, int plan)
        {
            if (plan == -1) return true;
            if (plan < 0 || plan > 0xffffff || participants != 4095) return false;
            for (int side = 0; side < 4; side++)
            {
                int members = 0;
                for (int i = 0; i < 12; i++) if (((plan >> (2*i)) & 3) == side) members++;
                if (members != 3) return false;
            }
            return true;
        }

        public int Survivors(int side)
        {
            int count = 0;
            for (int i = 0; i < 12; i++)
                if (Team(i) == side && (Alive & (1 << i)) != 0) count++;
            return count;
        }

        public int Score(int side) { return Kills[side] + (Finished ? 2 * Survivors(side) : 0); }

        public int Rank(int side)
        {
            int rank = 1;
            for (int i = 0; i < Teams; i++) if (Score(i) > Score(side)) rank++;
            return rank;
        }

        public bool Removed(int i) { return (Broken[i >> 6] & (1UL << (i & 63))) != 0; }

        // One 8 m cell plus a 1 m margin covers a simulation step and the body radius.
        internal Block[] Near(V at)
        {
            int x = (int)Math.Floor(at.X/8), z = (int)Math.Floor(at.Z/8);
            int key = x*256 + z;
            Block[] result;
            if (!nearby.TryGetValue(key, out result))
            {
                V center = new V(x*8+4,0,z*8+4);
                result = Array.FindAll(Solids, b => b.OverlapsXZ(center, 5));
                nearby.Add(key, result);
            }
            return result;
        }

        void Rebuild()
        {
            var blocks = new List<Block>(District.Streets);
            for (int i = 0; i < District.Panels.Length; i++)
                if (!Removed(i)) blocks.Add(District.Panels[i]);
            Solids = blocks.ToArray();
            nearby.Clear();
            Revision++;
        }

        public bool Break(int index)
        {
            if (Finished || index < 0 || index >= District.Panels.Length || Removed(index)) return false;
            Broken[index >> 6] |= 1UL << (index & 63);
            Rebuild();
            return true;
        }

        // Settle once after all participants have advanced for the same simulation tick.
        public void Tick(Trial[] players)
        {
            if (Finished) return;
            for (int i = 0; i < players.Length; i++)
                if (players[i] == null || players[i].Body.Out) Alive &= ~(1 << i);
            Remaining--;
            int sides = 0;
            for (int i = 0; i < Teams; i++) if (Survivors(i) > 0) sides++;
            Finished = Remaining == 0 || sides <= 1;
        }

        public bool Apply(int ticks, int alive, ulong[] broken, bool finished)
        {
            if (ticks < 0 || ticks > Duration || (alive & ~Participants) != 0 ||
                broken == null || broken.Length != Broken.Length) return false;
            int count = District.Panels.Length, tail = count % 64;
            if (tail > 0 && (broken[count/64] >> tail) != 0) return false;
            for (int i = (count+63)/64; i < broken.Length; i++)
                if (broken[i] != 0) return false;
            Remaining = ticks;
            Alive = alive;
            Finished = finished;
            for (int i = 0; i < Broken.Length; i++)
            {
                if (broken[i] == Broken[i]) continue;
                Array.Copy(broken, Broken, broken.Length);
                Rebuild();
                break;
            }
            return true;
        }

        public bool Contact(Trial source, Trial target, int value, Module part)
        {
            if (Finished || value <= 0 || source.Match != this || target.Match != this || target.Body.Out ||
                Team(source.Seat) == Team(target.Seat)) return false;
            for (int h = 0; h < 2 && value > 0; h++)
            {
                var shield = target.Powers.Find(h, Ability.Shield);
                if (shield != null && shield.Active) value = shield.Absorb(value);
            }
            if (value == 0) { source.Mark(ImpactKind.Guard); return true; }
            target.Body.Damage(part, value);
            target.Body.Spend(Math.Min(target.Body.Remaining, value * source.Tune.ContactLoss));
            if (target.Body.Out)
            {
                Kills[Team(source.Seat)]++;
                Alive &= ~(1 << target.Seat);
                target.Powers.Cancel();
            }
            source.Mark(target.Body.Out ? ImpactKind.Elimination : ImpactKind.Body);
            return true;
        }

        // Practice opponents pursue the nearest rival, changing course at obstacles.
        public void PracticeStep(Trial bot)
        {
            if (bot.Body.Out) return;
            var motor = bot.Player;
            double best = double.MaxValue;
            V delta = default(V);
            foreach (var t in bot.Field)
            {
                if (t == null || t.Body.Out || Team(t.Seat) == Team(bot.Seat)) continue;
                V d = t.Player.Position + V.Up * (t.Player.Height*.58) - motor.Eye;
                if (d.Length < best) { best = d.Length; delta = d; }
            }
            if (best == double.MaxValue) return;
            int elapsed = Duration - Remaining;
            int phase = elapsed + 37 * bot.Seat;
            double yaw = Math.Atan2(delta.X, delta.Z) - Math.Asin(Math.Min(.95,.62/Math.Max(best,.7)));
            motor.Aim(yaw, -Math.Asin(delta.Unit.Y));
            bot.Advance(Motor.Step, new InputFrame {
                Forward = best > 6 ? 1 : 0, Side = best < 6 || motor.Speed < 1 ? (phase/180%2 == 0 ? 1 : -1) : 0,
                Jump = phase % 133 == 0 && best > 6,
                Actions = (byte)(elapsed >= bot.Tune.PracticeGraceTicks && (best < 17 || motor.Speed < 1) && phase % 155 == 0 ? 32 : 0)
            });
        }
    }
}
