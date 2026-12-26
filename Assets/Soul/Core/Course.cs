using System;
using System.Collections.Generic;

namespace Soul
{
    public static class Course
    {
        public const double Hurdle = 9, Tunnel = 20, Finish = 35;
        public static readonly V Spawn = new V(0, 0, 0);
        public static readonly Block[] Solids = Create();

        static Block[] Create()
        {
            var blocks = new List<Block>();
            blocks.Add(new Block(new V(0, -0.5, 19), new V(30, 1, 54), 0x8ba3b5));
            foreach (int side in new[] { -1, 1 })
            {
                blocks.Add(new Block(new V(side * 14.6, 0.6, 19), new V(0.8, 1.2, 54), 0xc8d9df));
                blocks.Add(new Block(new V(0, 0.6, 19 + side * 26.6), new V(30, 1.2, 0.8), 0xc8d9df));
                // Side lanes give room for turning and testing different jump heights.
                blocks.Add(new Block(new V(side * 10, 0.33, 6), new V(4, 0.66, 4), 0xe1e8e4));
                blocks.Add(new Block(new V(side * 10, 0.75, 10), new V(4, 1.5, 4), 0x477192));
                blocks.Add(new Block(new V(side * 10, 1.25, 14), new V(4, 2.5, 4), 0xd9e7ea));
                blocks.Add(new Block(new V(side * 10, 1.7, 28), new V(5, 3.4, 10), 0x33526c));
                blocks.Add(new Block(new V(side * 3.7, 0.62, Tunnel), new V(0.6, 1.24, 5), 0x324962));
                blocks.Add(new Block(new V(side * 3.8, 2.8, Finish), new V(0.6, 5.6, 1.2), 0x214269));
            }
            blocks.Add(new Block(new V(0, 0.46, Hurdle), new V(8, 0.92, 0.72), 0xf86334));
            blocks.Add(new Block(new V(0, 1.97, Tunnel), new V(8, 1.46, 5), 0x22547b));
            blocks.Add(new Block(new V(0, 5.35, Finish), new V(8.2, 0.5, 1.2), 0xff6133));
            return blocks.ToArray();
        }
    }

    public enum ImpactKind : byte { None, Body, Elimination, Guard, Beacon, Structure }

    public sealed class Trial
    {
        // Low three bits identify the marker. Repeated hits advance the sequence.
        public byte Impact { get; private set; }
        public void Mark(ImpactKind kind)
        {
            Impact = (byte)(((Impact + 8) & 248) | (int)kind);
        }
        public void ApplyImpact(byte stamp) { Impact = stamp; }
        public readonly Tuning Tune;
        public Aptitude Profile { get; private set; }
        public VirtualBody Body { get; private set; }
        public AbilityRun Powers { get; private set; }
        public Trial[] Field { get; private set; }
        readonly Trial[] solo;
        public bool Cpu, Fill;
        public byte Order; // 0 automatic, 1 regroup, 2 flank
        public int Outfit;
        public bool TutorialDone;
        public double Aspect = 16.0 / 9;
        public readonly KeyboardState Keyboard = new KeyboardState();
        public Controls Bindings;
        public Motor Player { get; private set; }
        public int Stage { get; private set; }
        public double Time { get; private set; }
        public bool Paused { get; private set; }
        public const double LensRadius = .43; // Fraction of the viewport's shorter side.
        public bool InScope { get { return Powers.Zoomed && !Paused && !Body.Out; } }
        public V ViewOrigin { get { return InScope ? Player.Eye : Player.CameraPosition(); } }
        public double ViewAngle { get { return InScope ? Body.ViewAngle / Tune.ScopeZoom : Body.ViewAngle; } }
        public bool Complete { get { return Stage == 3; } }
        double accumulator;
        bool started;
        readonly V spawn;

        public Trial(Tuning tune, Controls bindings, V spawn = default(V), byte code = 0)
        {
            this.spawn = spawn;
            Field = solo = new[] { this };
            Tune = tune;
            Profile = new Aptitude(tune, code);
            Bindings = bindings;
            Reset();
        }

        public void Diagnose(byte code)
        {
            if (Profile.Code != 0 || code == 0) throw new InvalidOperationException("Diagnosis already locked or missing");
            Profile = new Aptitude(Tune, code);
            Reset();
        }

        public void JoinField(Trial[] participants)
        {
            Field = participants ?? solo;
            SyncWalls();
        }

        public bool Equip(int layout)
        {
            if (Field != solo || !Loadout.Valid(layout)) return false;
            Powers = new AbilityRun(this, layout);
            Reset();
            return true;
        }

        public CityMatch Match { get; private set; }
        public int Seat { get; private set; }
        Block[] Terrain { get { return Match == null ? Course.Solids : Match.Solids; } }
        Block[] cachedTerrain;

        public void SetMatch(CityMatch match, int seat)
        {
            Match = match;
            Seat = seat;
            Reset();
        }

        public void SyncWalls()
        {
            var terrain = Terrain;
            int count = terrain.Length;
            foreach (var t in Field)
            {
                if (t == null || t.Body.Out) continue;
                for (int hand = 0; hand < 2; hand++)
                {
                    var wall = t.Powers.Find(hand, Ability.Wall);
                    if (wall != null && wall.Active) count++;
                }
            }
            if (count == terrain.Length) { Player.Solids = terrain; cachedTerrain = null; return; }
            if (Player.Solids.Length != count || cachedTerrain != terrain)
            {
                Player.Solids = new Block[count];
                terrain.CopyTo(Player.Solids, 0);
                cachedTerrain = terrain;
            }
            int index = terrain.Length;
            foreach (var t in Field)
            {
                if (t == null || t.Body.Out) continue;
                for (int hand = 0; hand < 2; hand++)
                {
                    var wall = t.Powers.Find(hand, Ability.Wall);
                    if (wall != null && wall.Active) Player.Solids[index++] = t.Powers.Hands[hand].Barrier;
                }
            }
        }

        public void Reset()
        {
            Fill = false;
            Order = 0;
            Impact = 0;
            Powers = new AbilityRun(this, Powers == null ? Loadout.Initial : Powers.Layout);
            Body = new VirtualBody(Tune, Profile);
            cachedTerrain = null;
            V start = Match == null ? spawn : Match.Spawn(Seat);
            Player = new Motor(Tune, Terrain, start, Body) { City = Match };
            if (Match != null) Player.Aim(Math.Atan2(-start.X, -start.Z), .045);
            started = false;
            Stage = 0;
            Time = 0;
            Pause(false);
        }

        public void Pause(bool paused)
        {
            Powers.Cancel();
            Paused = paused;
            Keyboard.Clear();
            accumulator = 0;
        }

        public void Advance(double seconds)
        {
            if (Paused) return;
            Advance(seconds, null);
        }

        public void ApplyProgress(int stage, double time)
        {
            Stage = stage;
            Time = time;
        }

        // The host supplies held inputs, consuming a jump edge only once.
        public void Advance(double seconds, InputFrame? command)
        {
            if (Body.Out) return;
            accumulator += Math.Min(seconds, 0.1);
            while (accumulator + 1e-10 >= Motor.Step)
            {
                accumulator -= Motor.Step;
                InputFrame input = command ?? Keyboard.Consume(Bindings);
                SyncWalls();
                Powers.Tick(input);
                if (Body.Out) return;
                Player.Tick(input);
                if (command.HasValue)
                {
                    input.Jump = false;
                    input.Actions = 0;
                    input.RightClicks = 0;
                    command = input;
                }
                if (Match != null) continue;
                if (Player.Position.Y < -5) { Reset(); return; }
                if (!started && (Player.Speed > 0 || !Player.Grounded)) started = true;
                if (started && !Complete) Time += Motor.Step;
                CheckMovement();
            }
        }

        void CheckMovement()
        {
            var p = Player.Position;
            if (Math.Abs(p.X) > 3.35) return;
            if (Stage == 0 && Math.Abs(p.Z - Course.Hurdle) < 0.36 && p.Y >= 0.92)
                Stage = 1;
            else if (Stage == 1 && Math.Abs(p.Z - Course.Tunnel) < 0.25 && Player.Low)
                Stage = 2;
            else if (Stage == 2 && Math.Abs(p.Z - Course.Finish) < 0.4 && Player.Running && Player.Speed > 0)
                Stage = 3;
        }
    }
}
