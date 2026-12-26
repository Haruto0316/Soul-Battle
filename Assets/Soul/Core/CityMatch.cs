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

        // Tactical decisions run at 6 Hz per CPU. Movement, cooldowns, collision
        // and damage still go through exactly the same fixed steps as human input.
        readonly InputFrame[] plans = new InputFrame[12];
        readonly int[] targetSeat = new int[12];

        public int Role(int seat)
        {
            int index = 0;
            for (int i=0;i<seat;i++) if (Team(i)==Team(seat)) index++;
            return index;
        }

        public bool HasCpuAlly(Trial unit)
        {
            foreach (var ally in unit.Field)
                if (ally != null && ally.Cpu && !ally.Body.Out && Team(ally.Seat)==Team(unit.Seat))
                    return true;
            return false;
        }

        public Trial Leader(Trial unit)
        {
            foreach (var ally in unit.Field)
                if (ally != null && !ally.Cpu && !ally.Body.Out && Team(ally.Seat)==Team(unit.Seat))
                    return ally;
            return null;
        }

        static bool Clear(Trial unit, V delta)
        {
            foreach (var b in unit.Player.Solids)
                if (b.CameraFraction(unit.Player.Eye,delta)<.99) return false;
            return true;
        }

        // When a building cuts the direct route, follow the street grid to
        // the next intersection. Alternate the preferred axis between wings.
        static V Route(V here, V goal, int wing)
        {
            double x = Math.Round(here.X/District.Pitch)*District.Pitch;
            double z = Math.Round(here.Z/District.Pitch)*District.Pitch;
            double dx = goal.X-here.X, dz = goal.Z-here.Z;
            if (Math.Abs(x-here.X)<2 && Math.Abs(z-here.Z)<2)
            {
                if (Math.Abs(dx)>Math.Abs(dz)+(wing==0 ? 4 : -4)) x += Math.Sign(dx)*District.Pitch;
                else z += Math.Sign(dz)*District.Pitch;
            }
            else if (Math.Abs(x-here.X)<Math.Abs(z-here.Z))
                z = here.Z + 8*Math.Sign(dz);
            else x = here.X + 8*Math.Sign(dx);
            return new V(x-here.X,0,z-here.Z);
        }

        InputFrame Think(Trial bot, int elapsed)
        {
            int id = bot.Seat, role = Role(id);
            var m = bot.Player;
            V pos = m.Position;
            Trial lead = Leader(bot), target = null;
            int order = lead == null ? 0 : lead.Order;
            double best = double.MaxValue;
            // Bias both wings towards the same fight without ignoring nearby threats.
            int focus = -1;
            foreach (var ally in bot.Field)
                if (ally!=null && ally.Cpu && !ally.Body.Out && ally.Seat<id && Team(ally.Seat)==Team(id))
                {
                    focus = targetSeat[ally.Seat]-1;
                    break;
                }
            foreach (var enemy in bot.Field)
            {
                if (enemy == null || enemy.Body.Out || Team(enemy.Seat)==Team(id)) continue;
                V offset = enemy.Player.Position-pos;
                double cost = offset.Length;
                if (lead != null && (enemy.Player.Position-lead.Player.Position).Length<14) cost -= 6;
                if (enemy.Seat==focus) cost -= order==2 ? 12 : 5;
                if (enemy.Seat+1==targetSeat[id]) cost -= 2;
                if (cost<best) { best = cost; target = enemy; }
            }
            if (target==null) return default(InputFrame);
            targetSeat[id] = target.Seat+1;
            V delta = target.Player.Position+V.Up*(target.Player.Height*.57)-m.Eye;
            double range = delta.Length;
            bool clear = Clear(bot,delta);
            int wing = (id+role)%2;
            double sign = wing==0 ? 1 : -1;
            V goal = target.Player.Position;
            bool guard = lead!=null && order==1;
            bool regroup = guard && (lead.Player.Position-pos).Length>5;
            if (regroup) goal = lead.Player.Position + V.Right.Turn(lead.Player.Yaw)*(role==1 ? 2 : -2);
            else if (!guard && (order==2 || role==1) && range>9)
                goal += new V(delta.Z,0,-delta.X).Unit*((role==1 ? 1 : -1)*(order==2 ? 9 : 4));
            V move = goal-pos;
            if (move.Length>8 && !Clear(bot,move)) move = Route(pos,goal,wing);
            bool sniper = role==2 && clear && range>15 && range<50 && !regroup;
            double stand = role==0 ? 3 : sniper ? 32 : 11;
            bool fight = clear && range<(sniper ? 50 : 17);
            bool moving = regroup || (!guard && (!fight || range>stand));
            double yaw = Math.Atan2(delta.X,delta.Z);
            var input = new InputFrame();
            if (moving)
            {
                yaw = Math.Atan2(move.X,move.Z);
                input.Forward = 1;
                input.Dash = !fight && move.Length>9;
                if (m.Speed<.7 && elapsed>100)
                {
                    input.Side = (elapsed/240+id)%2==0 ? 1 : -1;
                    input.Jump = m.Grounded;
                }
            }
            else
            {
                if (!guard || fight) input.Side = (elapsed/200+id)%2==0 ? 1 : -1;
                if (role!=0 && range<5) input.Forward = -1;
            }
            var powers = bot.Powers;
            bool melee = role==0 && range<3.5;
            int slot = sniper ? 2 : melee ? 1 : 0;
            if (powers.Hands[0].Selected!=slot) input.Actions = (byte)(1<<slot);
            if (powers.Focus!=0) input.Actions |= 8;
            if (!sniper && powers.Hands[1].Selected!=0 && powers.Focus==0) input.Actions = 9;
            if (sniper && powers.Slots[2].Amount==0) input.Actions |= 64;
            if (!sniper && !melee && clear && range<13 && (elapsed/20+id)%47==0)
                input.Actions |= 16;
            int rate = sniper ? 10 : melee ? 4 : 6;
            if (elapsed>=bot.Tune.PracticeGraceTicks && (elapsed/20+id)%rate==0 &&
                (fight || (!clear && range<17)) && !regroup)
            {
                yaw = Math.Atan2(delta.X,delta.Z) - (sniper ? 0 : Math.Asin(Math.Min(.95,.62/Math.Max(range,.7))));
                yaw += Math.Sin(elapsed*.021+id)*.012;
                input.Actions |= (byte)(sniper || melee ? 16 : 32);
                if (sniper) input.Held = 2;
            }
            m.Aim(yaw,-Math.Asin(delta.Unit.Y));
            return input;
        }

        public void PracticeStep(Trial bot)
        {
            if (bot.Body.Out) return;
            int elapsed = Duration-Remaining, id = bot.Seat;
            if (elapsed==0 || (elapsed+id*7)%20==0) plans[id] = Think(bot,elapsed);
            bot.Advance(Motor.Step,plans[id]);
            plans[id].Actions = 0;
            plans[id].Jump = false;
        }
    }
}
