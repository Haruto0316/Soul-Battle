using System;
using System.Collections.Generic;

namespace Soul
{
    // Permanent streets plus individually removable facade panels and roof tiles.
    public static class District
    {
        public const double Edge = 28;
        public static readonly Block[] Streets, Panels;
        public static readonly V[] Starts = {
            new V(-23,0,0), new V(23,0,0), new V(0,0,-23), new V(0,0,23),
            new V(-22,0,-21), new V(22,0,-21), new V(-22,0,21), new V(22,0,21),
            new V(-11,0,-22), new V(11,0,-22), new V(-11,0,22), new V(11,0,22),
            new V(-14,0,0), new V(14,0,0), new V(0,0,-14), new V(0,0,14)
        };

        static District()
        {
            var fixedParts = new List<Block>();
            var panels = new List<Block>();
            fixedParts.Add(new Block(new V(0,-.5,0), new V(56,1,56), 0x526479));
            for (int x = -1; x <= 1; x += 2)
            {
                fixedParts.Add(new Block(new V(27.8*x,2,0), new V(.4,4,56), 0x344c67));
                fixedParts.Add(new Block(new V(0,2,27.8*x), new V(56,4,.4), 0x344c67));
                for (int z = -1; z <= 1; z += 2)
                {
                    int color = x*z > 0 ? 0xf08446 : 0x138baf;
                    V c = new V(12*x,0,12*z);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        panels.Add(new Block(c + new V(s*4.85,1.85,0), new V(.3,3.7,10), color));
                        for (int k = -1; k <= 1; k += 2)
                        {
                            panels.Add(new Block(c + new V(3.1*k,1.85,s*4.85), new V(3.2,3.7,.3), 0xd8e5ea));
                            panels.Add(new Block(c + new V(2.5*k,3.85,2.5*s), new V(5,.3,5), 0x90adbf));
                        }
                    }
                    for (int i = 0; i < 4; i++)
                        fixedParts.Add(new Block(new V(18.45*x,.5*(i+1),(7.5+i*2.5)*z),
                            new V(2.9,i+1,2.5), 0x648198));
                    fixedParts.Add(new Block(new V(4.6*x,.6,4.6*z), new V(3,1.2,1.4), color));
                    fixedParts.Add(new Block(new V(23*x,1,11*z), new V(2,2,5), 0x345675));
                }
            }
            Streets = fixedParts.ToArray();
            Panels = panels.ToArray();
            if (Panels.Length > 64) throw new InvalidOperationException("Panel mask exhausted");
        }

        public static bool Free(V p)
        {
            foreach (var group in new[] { Streets, Panels })
                foreach (var b in group)
                    if (b.Max.Y > p.Y && b.Min.Y < p.Y + Motor.Standing && b.OverlapsXZ(p, Motor.Radius)) return false;
            return Math.Abs(p.X) < Edge && Math.Abs(p.Z) < Edge;
        }
    }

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
        public ulong Broken { get; private set; }
        public Block[] Solids { get; private set; }
        public int Team(int seat) { return team[seat]; }
        public V Spawn(int seat) { return starts[seat]; }

        public CityMatch(int seed, int participants)
        {
            int count = 0;
            for (int i = 0; i < 12; i++) if ((participants & (1 << i)) != 0) count++;
            if (seed <= 0 || count < 2 || participants < 0 || participants >= 4096)
                throw new ArgumentException("Invalid city match");
            Seed = seed;
            Participants = Alive = participants;
            Teams = Math.Max(2, (count+2)/3);
            Remaining = Duration;
            var options = new List<V>(District.Starts);
            options.RemoveAll(p => !District.Free(p));
            if (options.Count < count) throw new InvalidOperationException("Insufficient clear spawns");
            var random = new Random(seed);
            int assigned = 0;
            for (int i = 0; i < 12; i++)
            {
                team[i] = -1;
                if ((participants & (1 << i)) == 0) continue;
                team[i] = assigned++ % Teams;
                int index = random.Next(options.Count);
                starts[i] = options[index];
                options.RemoveAt(index);
            }
            Rebuild();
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

        public bool Removed(int i) { return (Broken & (1UL << i)) != 0; }

        void Rebuild()
        {
            var blocks = new List<Block>(District.Streets);
            for (int i = 0; i < District.Panels.Length; i++)
                if (!Removed(i)) blocks.Add(District.Panels[i]);
            Solids = blocks.ToArray();
        }

        public bool Break(int index)
        {
            if (Finished || index < 0 || index >= District.Panels.Length || Removed(index)) return false;
            Broken |= 1UL << index;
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

        public bool Apply(int ticks, int alive, ulong broken, bool finished)
        {
            if (ticks < 0 || ticks > Duration || (alive & ~Participants) != 0 ||
                (broken >> District.Panels.Length) != 0) return false;
            Remaining = ticks;
            Alive = alive;
            Finished = finished;
            if (broken != Broken) { Broken = broken; Rebuild(); }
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
            if (value == 0) return true;
            target.Body.Damage(part, value);
            target.Body.Spend(Math.Min(target.Body.Remaining, value * source.Tune.ContactLoss));
            if (target.Body.Out)
            {
                Kills[Team(source.Seat)]++;
                Alive &= ~(1 << target.Seat);
                target.Powers.Cancel();
            }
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
            int phase = Duration - Remaining + 37 * bot.Seat;
            double yaw = Math.Atan2(delta.X, delta.Z) - Math.Asin(Math.Min(.95,.62/Math.Max(best,.7)));
            motor.Aim(yaw, -Math.Asin(delta.Unit.Y));
            bot.Advance(Motor.Step, new InputFrame {
                Forward = best > 6 ? 1 : 0, Side = best < 6 || motor.Speed < 1 ? (phase/180%2 == 0 ? 1 : -1) : 0,
                Jump = phase % 133 == 0 && best > 6,
                Actions = (byte)((best < 17 || motor.Speed < 1) && phase % 155 == 0 ? 32 : 0)
            });
        }
    }
}
