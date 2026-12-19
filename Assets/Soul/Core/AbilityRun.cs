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
        public bool Zoomed;
        // A zero step means the first adjustment has yet to be made.
        public int OutputStep;
        public int Output { get { return Math.Max(1, OutputStep); } }
        public bool DualOrb { get { return Selected(0).Def.Id == Ability.SoulOrb && Selected(1).Def.Id == Ability.SoulOrb; } }
        public bool Scoped { get { return Selected(0).Def.RequiresScope && Selected(0) == Selected(1); } }
        public byte Notice;
        public double NoticeTime;
        readonly Trial owner;

        public AbilityRun(Trial game, int layout)
        {
            if (!Loadout.Valid(layout)) throw new ArgumentException("Invalid equipment");
            Layout = layout;
            owner = game;
            for (int i = 0; i < Slots.Length; i++)
            {
                var def = game.Tune.Abilities.Equipped(layout, i);
                // Matching scope slots share a single magazine and timer.
                Slots[i] = i >= 3 && def.RequiresScope && Slots[i-3].Def == def ? Slots[i-3] : new AbilitySlot(def);
            }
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
            Zoomed = false;
        }

        void Select(int hand, int index)
        {
            if (Hands[hand].Selected == index) return;
            var previous = Selected(hand);
            if (previous.Def.Id == Ability.Shield && previous.Active) previous.End();
            Hands[hand].Cancel();
            Hands[hand].Selected = index;
            Zoomed = false;
            OutputStep = 0;
        }

        void Report(byte notice)
        {
            Notice = notice;
            NoticeTime = 1.1;
        }

        public void Tick(InputFrame input)
        {
            if (NoticeTime > 0) NoticeTime -= Motor.Step;
            for (int i = 0; i < Slots.Length; i++)
                if (i < 3 || Slots[i] != Slots[i-3]) Slots[i].Advance();
            if (input.Cancel) { Cancel(); return; }
            int edges = input.Actions;
            if ((edges & 8) != 0) Focus = 1 - Focus;
            for (int i = 0; i < 3; i++)
                if ((edges & (1 << i)) != 0)
                {
                    Select(Focus, i);
                    if (Slots[i] == Slots[i+3]) Select(1 - Focus, i);
                }
            if ((edges & 64) != 0)
            {
                var slot = Selected(Focus);
                if (slot.Def.RequiresScope && !Scoped) Report(10);
                else if (slot.Def.Capacity > slot.Amount && !slot.Reloading)
                {
                    slot.Reloading = true;
                    slot.Wait = slot.Def.Reload;
                    Hands[Focus].Cancel();
                }
                else Report(4);
            }
            int clicks = Math.Max(input.RightClicks, (edges & 32) != 0 ? 1 : 0);
            if (Scoped)
            {
                Zoomed = input.ToggleZoom ? Zoomed ^ ((clicks & 1) != 0) : (input.Held & 2) != 0;
                if ((edges & 16) != 0) Cast(0, 1);
                if (owner.Body.Out) Zoomed = false;
                return;
            }
            if (DualOrb)
            {
                if (clicks > 0) OutputStep = (OutputStep + clicks - 1) % 3 + 1;
                if ((edges & 16) != 0) Cast(0, Output);
                return;
            }
            for (int hand = 0; hand < 2 && !owner.Body.Out; hand++)
            {
                var h = Hands[hand];
                var slot = Selected(hand);
                bool press = (edges & (16 << hand)) != 0;
                bool held = (input.Held & (1 << hand)) != 0;
                if (!held) h.Repeating = false;
                if (slot.Def.RequiresScope)
                {
                    if (press) Report(10);
                }
                else if (press || (held && h.Repeating && slot.Wait == 0))
                {
                    h.Repeating = held && slot.Def.Id == Ability.MachineGun && !slot.Reloading;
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
            hand.Hit = ImpactKind.None;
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
            if (!m.Grounded || Math.Abs(m.Position.Y) > .001) return false;
            if (owner.Match == null && (wall.Min.X < -15 || wall.Max.X > 15 || wall.Min.Z < -8 || wall.Max.Z > 46))
                return false;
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
            V origin = owner.ViewOrigin, forward = m.Sight;
            bool wide = def.Id == Ability.Scorpion && hand.Wide;
            double width = wide ? 1.45 : def.Id == Ability.Blade ? 1.1 : .28 * hand.Power;
            double near = (m.Eye - origin).Dot(forward);
            double distance = near + def.Range * (wide ? .68 : 1);
            AbilitySlot obstacle = null;
            var city = owner.Match;
            int panel = -1;
            foreach (var b in city == null ? Course.Solids : District.Streets)
                distance *= b.CameraFraction(origin, forward * distance);
            if (city != null)
                for (int i = 0; i < District.Panels.Length; i++)
                {
                    if (city.Removed(i)) continue;
                    double f = District.Panels[i].CameraFraction(origin, forward * distance);
                    if (f < 1) { distance *= f; panel = i; }
                }
            foreach (Trial t in owner.Field)
            {
                if (t == null || t.Body.Out) continue;
                for (int i = 0; i < 2; i++)
                {
                    var wall = t.Powers.Find(i, Ability.Wall);
                    if (wall == null || !wall.Active) continue;
                    double f = t.Powers.Hands[i].Barrier.CameraFraction(origin, forward * distance);
                    if (f < 1) { distance *= f; obstacle = wall; }
                }
            }

            int value = def.Effect * hand.Power;
            if (city != null)
            {
                Trial target = null;
                Module module = Module.Drive;
                foreach (var t in owner.Field)
                {
                    if (t == null || t.Body.Out || city.Team(t.Seat) == city.Team(owner.Seat)) continue;
                    V delta = t.Player.Position + V.Up * (t.Player.Height*.5) - origin;
                    double along = delta.Dot(forward);
                    V off = delta - forward * along;
                    double radius = Motor.Radius + width;
                    if (along < near - .2 || along >= distance || off.X*off.X + off.Z*off.Z > radius*radius ||
                        Math.Abs(off.Y) > t.Player.Height*.5 + width) continue;
                    distance = along;
                    target = t;
                    module = off.Y < -.45 ? Module.Sensor : off.Y > .45 ? Module.Lift : Module.Drive;
                }
                hand.Distance = Math.Max(0, distance);
                if (target != null)
                {
                    if (!city.Contact(owner, target, value, module)) return;
                    hand.Hit = (ImpactKind)(owner.Impact & 7);
                    // A wide swing may land well away from the crosshair. Anchor it to the target.
                    V feet = target.Player.Position;
                    double y = Math.Max(.1,Math.Min(target.Player.Height-.1,origin.Y + forward.Y*distance - feet.Y));
                    V center = feet + V.Up*y;
                    double radius = hand.Hit == ImpactKind.Guard ? 1.02 : Motor.Radius;
                    hand.HitPoint = center + (origin-center).Unit * radius;
                }
                else if (obstacle != null || city.Break(panel))
                {
                    if (obstacle != null) obstacle.Absorb(value);
                    Mark(hand,obstacle != null ? ImpactKind.Guard : ImpactKind.Structure,origin + forward*distance);
                }
                return;
            }
            V? hit = null;
            foreach (V beacon in Beacons)
            {
                V delta = beacon - origin;
                double along = delta.Dot(forward);
                if (along < near - .2 || along > distance || (delta - forward * along).Length > .52 + width) continue;
                distance = along;
                hit = beacon;
            }
            hand.Distance = distance;
            if (hit.HasValue)
            {
                Score = Math.Min(65535, Score + value);
                Hits = (Hits + 1) % 3;
                Mark(hand,ImpactKind.Beacon,hit.Value);
                if (Hits == 0) Feedback(12);
            }
            else if (obstacle != null)
            {
                obstacle.Absorb(value);
                Mark(hand,ImpactKind.Guard,origin + forward*distance);
            }
        }

        void Mark(HandState hand, ImpactKind kind, V point)
        {
            hand.Hit = kind;
            hand.HitPoint = point;
            owner.Mark(kind);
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
