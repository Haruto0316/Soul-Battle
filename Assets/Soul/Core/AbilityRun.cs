using System;

namespace Soul
{
    public sealed class AbilityRun
    {
        public static readonly V[] Beacons = {
            new V(.62, 1.12, 2.8), new V(-5, 1.3, 6), new V(5, 1.3, 12),
            new V(-5, 1.5, 25), new V(5, 1.6, 39)
        };
        public readonly HandState[] Hands = { new HandState(), new HandState() };
        public readonly AbilitySlot[] Slots = new AbilitySlot[6];
        public readonly int Layout;
        public int Focus, Score, Hits;
        public byte Notice;
        public double NoticeTime;
        readonly Trial owner;

        public AbilityRun(Trial game, int layout)
        {
            if (!Loadout.Valid(layout)) throw new ArgumentException("Invalid equipment");
            Layout = layout;
            owner = game;
            for (int i = 0; i < 6; i++) Slots[i] = new AbilitySlot(game.Tune.Abilities[Loadout.At(layout, i)]);
        }

        public AbilitySlot Selected(int hand) { return Slots[hand * 3 + Hands[hand].Selected]; }
        public AbilitySlot Find(int hand, Ability id)
        {
            for (int i = hand * 3; i < hand * 3 + 3; i++)
                if (Slots[i].Def.Id == id) return Slots[i];
            return null;
        }

        public void Cancel()
        {
            Hands[0].Cancel();
            Hands[1].Cancel();
        }

        void Report(byte notice)
        {
            Notice = notice;
            NoticeTime = 1.1;
        }

        public void Tick(InputFrame input)
        {
            if (NoticeTime > 0) NoticeTime -= Motor.Step;
            foreach (var slot in Slots) slot.Advance();
            if (input.Cancel) { Cancel(); return; }
            int edges = input.Actions;
            if ((edges & 8) != 0) Focus = 1 - Focus;
            for (int i = 0; i < 3; i++)
                if ((edges & (1 << i)) != 0 && Hands[Focus].Selected != i)
                {
                    var previous = Selected(Focus);
                    if (previous.Def.Id == Ability.Shield && previous.Active) previous.End();
                    Hands[Focus].Cancel();
                    Hands[Focus].Selected = i;
                }
            if ((edges & 64) != 0)
            {
                var slot = Selected(Focus);
                if (slot.Def.Capacity > slot.Amount && !slot.Reloading)
                {
                    slot.Reloading = true;
                    slot.Wait = slot.Def.Reload;
                    Hands[Focus].Cancel();
                }
                else Report(4);
            }
            for (int hand = 0; hand < 2 && !owner.Body.Out; hand++)
            {
                var h = Hands[hand];
                var slot = Selected(hand);
                bool press = (edges & (16 << hand)) != 0;
                bool held = (input.Held & (1 << hand)) != 0;
                if (!held) h.Repeating = false;
                if (slot.Def.Id == Ability.Asteroid)
                {
                    if (press && slot.Wait == 0) h.Charge = Motor.Step;
                    if (h.Charge == 0) continue;
                    if (held) { h.Charge = Math.Min(1, h.Charge + Motor.Step); continue; }
                    int level = h.Level;
                    h.Charge = 0;
                    Cast(hand, level);
                }
                else if (press || (held && h.Repeating && slot.Wait == 0))
                {
                    h.Repeating = held && slot.Def.Id == Ability.Gunner && !slot.Reloading;
                    Cast(hand, 1);
                }
            }
        }

        void Cast(int index, int power)
        {
            var hand = Hands[index];
            var slot = Selected(index);
            var def = slot.Def;
            if (slot.Wait > 0) { Report(1); return; }
            if (def.Capacity > 0 && slot.Amount == 0) { hand.Cancel(); Report(2); return; }
            Block barrier = default(Block);
            if (def.Id == Ability.Wall && !Placement(def.Range, out barrier)) { Report(3); return; }
            if (!owner.Body.Spend(def.Cost * power)) { hand.Cancel(); Report(5); return; }
            if (def.Capacity > 0) slot.Amount--;
            slot.Wait = def.Delay;
            if (def.Durability > 0)
            {
                slot.Wait = def.Duration;
                slot.Amount = def.Durability;
                if (def.Id == Ability.Wall) { hand.Barrier = barrier; owner.SyncWalls(); }
            }
            if (def.Id == Ability.Scorpion) hand.Wide = !hand.Wide;
            hand.Last = def.Id;
            hand.Power = power;
            hand.Serial++;
            if (def.Effect > 0) Pulse(hand, def);
        }

        public static Block Wall(V center, bool acrossX)
        {
            return new Block(center, acrossX ? new V(3, 2.4, .24) : new V(.24, 2.4, 3), 0x65bdff);
        }

        bool Placement(double distance, out Block wall)
        {
            Motor m = owner.Player;
            V forward = V.Ahead.Turn(m.Yaw);
            V center = m.Position + forward * distance;
            wall = Wall(new V(center.X, 1.2, center.Z), Math.Abs(forward.Z) >= Math.Abs(forward.X));
            if (!m.Grounded || Math.Abs(m.Position.Y) > .001 || wall.Min.X < -15 || wall.Max.X > 15 ||
                wall.Min.Z < -8 || wall.Max.Z > 46) return false;
            foreach (var b in owner.Player.Solids)
            {
                if (b.Max.Y <= 0) continue;
                if (b.CameraFraction(m.Eye, wall.Center - m.Eye) < 1 ||
                    (b.Min.Y < wall.Max.Y && b.Min.X < wall.Max.X && b.Max.X > wall.Min.X &&
                    b.Min.Z < wall.Max.Z && b.Max.Z > wall.Min.Z)) return false;
            }
            foreach (var t in owner.Field)
                if (t != null && wall.OverlapsXZ(t.Player.Position, Motor.Radius)) return false;
            return true;
        }

        void Pulse(HandState hand, AbilityDef def)
        {
            var m = owner.Player;
            V origin = m.CameraPosition(), forward = m.Sight;
            bool wide = def.Id == Ability.Scorpion && hand.Wide;
            double width = wide ? 1.45 : def.Id == Ability.Blade ? 1.1 : .28;
            double near = (m.Eye - origin).Dot(forward);
            double distance = near + def.Range * (wide ? .68 : 1);
            AbilitySlot obstacle = null;
            foreach (var b in Course.Solids) distance *= b.CameraFraction(origin, forward * distance);
            foreach (Trial t in owner.Field)
            {
                if (t == null) continue;
                for (int i = 0; i < 2; i++)
                {
                    var wall = t.Powers.Find(i, Ability.Wall);
                    if (wall == null || !wall.Active) continue;
                    double f = t.Powers.Hands[i].Barrier.CameraFraction(origin, forward * distance);
                    if (f < 1) { distance *= f; obstacle = wall; }
                }
            }

            bool hit = false;
            foreach (V beacon in Beacons)
            {
                V delta = beacon - origin;
                double along = delta.Dot(forward);
                if (along < near - .2 || along > distance || (delta - forward * along).Length > .52 + width) continue;
                distance = along;
                hit = true;
            }
            hand.Distance = distance;
            int value = def.Effect * hand.Power;
            if (hit)
            {
                Score = Math.Min(65535, Score + value);
                Hits = (Hits + 1) % 3;
                Report(6);
                if (Hits == 0) Feedback(12);
            }
            else if (obstacle != null)
            {
                obstacle.Absorb(value);
                Report(9);
            }
        }

        // Every third contact returns a training pulse to the participant who triggered it.
        public void Feedback(int value)
        {
            if (value <= 0 || owner.Body.Out) return;
            for (int i = 0; i < 2 && value > 0; i++)
            {
                var shield = Find(i, Ability.Shield);
                if (shield != null && shield.Active) value = shield.Absorb(value);
            }
            if (value > 0) owner.Body.Damage(Module.Drive, value);
            Report(value == 0 ? (byte)7 : (byte)8);
        }
    }
}
