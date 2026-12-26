using System;
using System.IO;
using Soul;

static class Checks
{
    static int passed;
    static Tuning tune;
    static Trial Game() { return new Trial(tune, new Controls()); }

    static void Check(bool ok, string name)
    {
        if (!ok) { Console.Error.WriteLine("FAIL " + name); Environment.Exit(1); }
        Console.WriteLine("PASS " + name);
        passed++;
    }

    static bool Close(double a, double b) { return Math.Abs(a - b) < 0.00001; }

    static void Hold(Trial t, string key, int steps)
    {
        t.Keyboard.Press(key, t.Bindings);
        for (int i = 0; i < steps; i++) t.Advance(Motor.Step);
        t.Keyboard.Release(key);
    }

    static void Movement()
    {
        var t = Game();
        Hold(t, "W", 120);
        Check(Close(t.Player.Position.Z, tune.Walk), "walk speed");
        t.Reset();
        t.Keyboard.Press("D", t.Bindings);
        Hold(t, "W", 120);
        Check(Close(t.Player.Position.Length, tune.Walk), "diagonal normalization");
        t.Reset();
        t.Player.Look(750, 10000, 10);
        Hold(t, "W", 120);
        Check(Close(t.Player.Position.X, tune.Walk) && Close(t.Player.Pitch, 72 * Motor.Radians), "yaw and pitch");
        t.Player.Look(0, -30000, 10);
        Check(Close(t.Player.Pitch, -55 * Motor.Radians), "pitch minimum");
        t.Reset();
        Hold(t, "W", 360);
        Check(Close(t.Player.Position.Z, Course.Hurdle - 0.36 - Motor.Radius), "collision");
        t.Keyboard.Press("W", t.Bindings);
        Hold(t, "D", 60);
        Check(t.Player.Position.X > 1 && t.Player.Position.Z < Course.Hurdle, "wall slide");
        t.Reset();
        Hold(t, "S", 300);
        t.Player.Look(0, -10 / 0.12, 10);
        Check(t.Player.CameraPosition().Z < -9, "camera above low parapet");
        t.Player.Look(0, -400, 10);
        Check(t.Player.CameraPosition().Z > -7.2, "camera clipping");
        t.Reset();
        Hold(t, "Space", 10);
        double peak = 0;
        for (int i = 0; i < 65; i++)
        {
            Hold(t, "Space", 1);
            peak = Math.Max(peak, t.Player.Position.Y);
        }
        Check(Math.Abs(peak - tune.Jump) < 0.001, "jump height and no air jumps");
        Hold(t, "A", 25);
        Check(t.Player.Grounded, "landing");
        var m = new Motor(tune, new [] {
            new Block(new V(0, -0.5, 0), new V(10, 1, 10), 0),
            new Block(new V(0, 2.5, 0), new V(10, 1, 10), 0) }, new V());
        for (int i = 0; i < 25; i++) m.Tick(new InputFrame { Jump = true });
        Check(m.Position.Y + m.Height <= 2 && m.Velocity.Y < 0, "ceiling stops ascent");
        t.Reset();
        t.Keyboard.Press("W", t.Bindings);
        for (int i = 0; i < 144; i++) t.Advance(1.0 / 144);
        Check(Close(t.Player.Position.Z, tune.Walk), "fixed step at 144 Hz");
    }

    static void Settings()
    {
        var t = Game();
        var c = t.Bindings;
        c.ToggleCrouch = c.ToggleDash = c.ToggleZoom = true;
        c.Sensitivity = 18;
        c.Bind(Command.Forward, "Mouse1");
        Check(c[Command.UseLeft] == "W", "duplicate binding swapped");
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, c.Serialize());
            var read = Controls.Parse(File.ReadAllText(path));
            Check(read.Serialize() == c.Serialize(), "bindings, toggles, sensitivity on disk");
        }
        finally { File.Delete(path); }
        var old = Controls.Parse(c.Serialize().Substring(0, c.Serialize().LastIndexOf('|')));
        Check(!old.ToggleZoom && old.ToggleDash && old.Sensitivity == 18 && old[Command.UseLeft] == "W", "upgrade previous bindings");
        var defaults = new Controls().Serialize();
        Check(Controls.Parse("broken").Serialize() == defaults &&
              Controls.Parse(c.Serialize().Replace("Mouse1", "S")).Serialize() == defaults &&
              Controls.Parse(c.Serialize().Replace("18", "31")).Serialize() == defaults, "corrupt profiles");
        Hold(t, "LeftShift", 1);
        Hold(t, "Mouse1", 30);
        Check(Close(t.Player.Speed, tune.Dash), "dash toggle");
        Hold(t, "LeftCtrl", 1);
        Hold(t, "Mouse1", 30);
        Check(t.Player.Low && Close(t.Player.Speed, tune.Crouch), "crouch overrides dash");
        t.Pause(true);
        var before = t.Player.Position;
        t.Advance(0.1);
        Check(Close((t.Player.Position - before).Length, 0), "paused");
        t.Pause(false);
        t.Advance(0.1);
        Check(!t.Player.Running && !t.Player.Low && t.Player.Speed == 0, "cleared input on resume");
    }

    static void CourseRun()
    {
        var t = Game();
        t.Keyboard.Press("W", t.Bindings);
        Hold(t, "LeftShift", 88);
        Hold(t, "Space", 80);
        Check(t.Stage == 1 && t.Player.Position.Z > 10, "hurdle checkpoint");
        Hold(t, "W", 180);
        Check(Close(t.Player.Position.Z, 17.5 - Motor.Radius), "standing blocked");
        t.Keyboard.Press("W", t.Bindings);
        Hold(t, "LeftCtrl", 70);
        Hold(t, "Space", 80);
        Check(t.Player.Low && t.Player.Grounded && t.Stage == 2, "forced crouch and blocked jump");
        Check(t.Player.CameraPosition().Y < 1.24, "camera below passage roof");
        Hold(t, "W", 110);
        Check(!t.Player.Low && t.Player.Position.Z > 23, "stand on exit");
        t.Keyboard.Press("W", t.Bindings);
        Hold(t, "LeftShift", 154);
        Check(t.Complete, "complete in order");
        double finish = t.Time;
        t.Advance(0.1);
        Check(t.Time == finish, "finish timer");
        t.Reset();
        Check(t.Stage == 0 && t.Time == 0 && t.Player.Position.Length == 0, "restart");
    }

    static void SoulChecks()
    {
        Check(Aptitude.Limit(-1) == 0 && Aptitude.Limit(0) == 0 && Aptitude.Limit(1000) == 1000 &&
            Aptitude.Limit(5000) == 5000 && Aptitude.Limit(5001) == 5000, "soul limits");
        bool budget = true;
        for (int code = 1; code <= Aptitude.Patterns; code++)
        {
            var p = new Aptitude(tune, (byte)code);
            double total = (p.Maximum - 1000.0) / tune.Soul.SoulStep + (p.SpeedFactor - 1) / tune.Soul.SpeedStep +
                (p.ViewAngle - tune.FieldOfView) / tune.Soul.ViewStep + (p.JumpHeight - tune.Jump) / tune.Soul.JumpStep;
            budget &= Enum.IsDefined(typeof(Passive), p.Ability) && Close(total, p.Ability == Passive.None ? 1 : 0);
        }
        Check(budget, "equal budget for all 243 profiles");
        var t = Game();
        t.Diagnose(Aptitude.Encode(new[] { 1, 0, 0, 0, 2 }));
        Check(t.Body.Remaining < 1000 && t.Profile.Ability == Passive.Awareness, "tradeoff and awareness");
        Hold(t, "W", 120);
        Check(t.Player.Position.Z > tune.Walk, "speed bonus affects movement");
        bool locked = false;
        try { t.Diagnose(1); } catch (InvalidOperationException) { locked = true; }
        Check(locked, "locked diagnosis");
        var b = t.Body;
        Check(!b.Spend(-1) && !b.Spend(5001) && b.Spend(10) &&
            b.Integrity(Module.Drive) == tune.Soul.Durability(Module.Drive), "spending independent of durability");
        b.Damage(Module.Drive, 500);
        int after = b.Remaining;
        b.Damage(Module.Drive, 5);
        Hold(t, "W", 240);
        Check(b.Remaining == after && after < t.Profile.Maximum - 10 && t.Player.Speed < tune.Walk,
            "broken drive, no recovery or repeated loss");
        b.Damage(Module.Lift, 500);
        b.Damage(Module.Sensor, 500);
        Check(b.JumpHeight < tune.Jump && b.ViewAngle < tune.FieldOfView, "lift and sensor penalties");
        V position = t.Player.Position;
        b.Spend(b.Remaining);
        Hold(t, "D", 60);
        Check(b.Out && (position - t.Player.Position).Length == 0, "elimination");
        t.Reset();
        Check(t.Body.Remaining == t.Profile.Maximum && t.Profile == b.Profile &&
            t.Body.Integrity(Module.Drive) == tune.Soul.Durability(Module.Drive), "new run preserves profile only");
    }

    static void Tap(Trial t, params string[] keys)
    {
        foreach (string key in keys) t.Keyboard.Press(key, t.Bindings);
        foreach (string key in keys) t.Keyboard.Release(key);
        t.Advance(Motor.Step);
    }

    static void WaitFor(Trial t, double seconds)
    {
        for (int i = 0; i < seconds * 120; i++) t.Advance(Motor.Step);
    }

    static void Powers()
    {
        var t = Game();
        int pack = t.Powers.Layout;
        Check(!t.Equip(0) && Loadout.Replace(pack, 1, Ability.Shield) == pack, "same-hand duplicate refused");
        Check(t.Equip(Loadout.Replace(pack, 3, Ability.Shield)), "same ability on opposite hands");
        Tap(t, "Mouse1", "Mouse2");
        Check(t.Powers.Slots[0].Active && t.Powers.Slots[3].Active && t.Body.Remaining == 988, "simultaneous independent shields");
        t.Powers.Feedback(40);
        Check(!t.Powers.Slots[0].Active && t.Powers.Slots[3].Amount == 32 && t.Body.Remaining == 988, "shield absorbs before body");
        Tap(t, "Mouse1");
        Check(!t.Powers.Slots[0].Active && t.Body.Remaining == 988, "broken shield unavailable");
        WaitFor(t, 3.1);
        Tap(t, "Mouse1");
        Check(t.Powers.Slots[0].Active, "shield reuse");
        t.Equip(pack);
        Tap(t, "D2");
        Check(t.Powers.Selected(0).Def.Id == Ability.Blade && t.Powers.Selected(1).Def.Id == Ability.SoulOrb &&
            t.Body.Remaining == 1000 && t.Powers.Score == 0, "selection has no activation");
        Tap(t, "Mouse1", "Mouse2");
        Check(t.Powers.Score == 30 && t.Body.Remaining == 993, "two short taps in one frame");
        Check(t.Powers.Hands[0].Hit == ImpactKind.Beacon && t.Powers.Hands[1].Hit == ImpactKind.Beacon &&
            (t.Powers.Hands[0].HitPoint - AbilityRun.Beacons[0]).Length == 0, "both hands record beacon contact independently");
        WaitFor(t, .7);
        Hold(t, "Mouse2", 120);
        Check(t.Body.Remaining == 983 && t.Powers.Score == 42 && t.Body.Integrity(Module.Drive) == 28,
            "single orb fires on press at base power, third hit feedback");
        Tap(t);
        Check(t.Powers.Score == 42, "release has no extra effect");
        t.Reset();
        Tap(t, "E", "D2");
        Hold(t, "Mouse2", 410);
        Check(t.Powers.Slots[4].Amount == 0 && t.Powers.Score == 100, "continuous ability stops at empty");
        Tap(t, "R");
        Tap(t, "Mouse2");
        Check(t.Powers.Slots[4].Reloading && t.Powers.Slots[4].Amount == 0, "cannot activate during reload");
        Tap(t, "D3");
        Tap(t, "Mouse1");
        Check(t.Powers.Slots[5].Amount == 2 && t.Powers.Slots[4].Reloading, "independent long-range capacity");
        WaitFor(t, 1.7);
        Check(t.Powers.Slots[4].Amount == 20 && t.Powers.Slots[5].Amount == 2, "reload follows its own slot");
        t.Equip(Loadout.Replace(pack, 2, Ability.Wall));
        Tap(t, "D3", "Mouse1");
        Hold(t, "W", 120);
        Check(t.Powers.Slots[2].Active && t.Player.Position.Z < 2.7, "placed wall blocks movement");
        WaitFor(t, 7.1);
        Hold(t, "W", 60);
        Check(t.Player.Position.Z > 3 && !t.Powers.Slots[2].Active, "wall expires");
        t.Reset();
        Tap(t, "Space");
        Tap(t, "D3", "Mouse1");
        Check(!t.Powers.Slots[2].Active && t.Body.Remaining == 1000, "invalid placement costs nothing");
        t.Equip(Loadout.Replace(pack, 0, Ability.Scorpion));
        Tap(t, "Mouse1");
        bool wide = t.Powers.Hands[0].Wide;
        WaitFor(t, .6);
        Tap(t, "Mouse1");
        Check(wide && !t.Powers.Hands[0].Wide && t.Powers.Score == 32, "shape alternates");
        t.Body.Spend(t.Body.Remaining-1);
        Tap(t, "Mouse2");
        Check(t.Body.Remaining == 1 && t.Powers.Hands[1].Serial == 0, "insufficient soul");
    }

    static void PairedAbilities()
    {
        var t = Game();
        int single = Loadout.Replace(Loadout.Initial, 2, Ability.Wall);
        t.Equip(single);
        Tap(t, "E", "D3", "Mouse2");
        Check(!t.Powers.Scoped && t.Body.Remaining == 1000 && t.Powers.Notice == 10, "one scope slot locked");
        t.Equip(Loadout.Replace(single, 1, Ability.Sniper));
        Tap(t, "D2");
        Tap(t, "E", "D3");
        Hold(t, "Mouse2", 4);
        Tap(t, "Mouse1", "R");
        Check(!t.Powers.Zoomed && t.Body.Remaining == 1000 && t.Powers.Score == 0, "different scope numbers locked");
        t.Equip(Loadout.Initial);
        Tap(t, "D3");
        Check(t.Powers.Scoped && t.Powers.Selected(0) == t.Powers.Selected(1), "matching scope selects both hands");
        Hold(t, "Mouse2", 8);
        Check(t.Powers.Zoomed && Close(t.ViewAngle, t.Body.ViewAngle / tune.ScopeZoom) && t.Body.Remaining == 1000,
            "hold zoom does not fire");
        Tap(t, "Mouse1");
        Check(!t.Powers.Zoomed && t.Powers.Score == 34 && t.Body.Remaining == 993 && t.Powers.Selected(1).Amount == 2,
            "release zoom and fire once");
        Tap(t, "E", "R");
        WaitFor(t, 1.4);
        Check(t.Powers.Selected(0).Reloading, "shared timer advances once");
        WaitFor(t, 1.1);
        Check(t.Powers.Selected(0).Amount == 3, "reload from either hand");
        t.Bindings.ToggleZoom = true;
        Tap(t, "Mouse2");
        Tap(t);
        Check(t.Powers.Zoomed, "toggle zoom persists");
        Tap(t, "Mouse2");
        Check(!t.Powers.Zoomed, "second toggle zooms out");
        Tap(t, "Mouse2");
        Tap(t, "D1");
        Check(!t.Powers.Zoomed && !t.Powers.Scoped, "leaving paired slots resets scope");
        Tap(t, "E", "D3", "Mouse2");
        Check(t.Powers.Zoomed, "reselect from unchanged hand");
        t.Pause(true);
        Check(!t.Powers.Zoomed && Close(t.ViewAngle, t.Body.ViewAngle), "menu clears zoom");
        t.Pause(false);

        t.Equip(Loadout.Replace(Loadout.Initial, 1, Ability.SoulOrb));
        Tap(t, "D2");
        Hold(t, "Mouse2", 130);
        Check(t.Powers.DualOrb && t.Powers.OutputStep == 1 && t.Body.Remaining == 1000, "first click selects low, no repeat");
        Tap(t, "Mouse2");
        Tap(t, "Mouse1");
        Check(t.Powers.Score == 24 && t.Body.Remaining == 992 && t.Powers.Output == 2, "medium orb");
        Tap(t, "Mouse2");
        WaitFor(t, .7);
        Tap(t, "Mouse1");
        Check(t.Powers.Score == 60 && t.Body.Remaining == 980 && t.Powers.Output == 3, "high orb");
        Tap(t, "Mouse2");
        Check(t.Powers.OutputStep == 1 && t.Body.Remaining == 980, "fourth adjustment wraps");
        Tap(t, "E", "D2");
        Check(!t.Powers.DualOrb && t.Powers.OutputStep == 0, "changing either slot resets output");
        WaitFor(t, .7);
        Tap(t, "Mouse1");
        Check(t.Powers.Hands[0].Power == 1 && t.Powers.Score == 72, "left single orb");
        t.Reset();
        Tap(t, "D2");
        t.Player.Aim(.17, -.17);
        Tap(t, "Mouse1");
        Check(t.Powers.Score == 0, "small orb misses offset target");
        WaitFor(t, .7);
        t.Advance(.05, new InputFrame { Actions = 48, RightClicks = 3 });
        Check(t.Powers.Score == 36 && t.Powers.Output == 3, "larger orb hits offset target");
        WaitFor(t, .7);
        t.Body.Spend(t.Body.Remaining - 11);
        Tap(t, "Mouse1");
        Check(t.Body.Remaining == 11 && t.Powers.Score == 36, "maximum output requires full cost");
    }

    static void EquipmentOptions()
    {
        int pack = Loadout.Initial;
        Check(Loadout.Valid(pack) && Loadout.Option(pack, 1) == 0 && Loadout.Option(pack, 4) == 0,
            "old loadouts start at first option");
        Check(!Loadout.Valid(pack | (5 << 18)) && !Loadout.Valid(pack | (6 << 23)) &&
            !Loadout.Valid(pack | (1 << 28)) && Loadout.Configure(pack, 4, 4) == pack &&
            Loadout.Configure(pack, 1, -1) == pack, "invalid equipment settings rejected");
        var t = Game();
        for (int i = 0; i < 4; i++)
        {
            int capacity = 20 * (i + 1);
            t.Equip(Loadout.Configure(pack, 4, i));
            Tap(t, "E", "D2");
            var slot = t.Powers.Selected(1);
            Check(slot.Amount == capacity, "starting capacity " + capacity);
            Hold(t, "Mouse2", 42);
            int left = slot.Amount;
            Tap(t, "R");
            WaitFor(t, .8);
            Check(slot.Reloading && slot.Amount == left && left < capacity, "partial reload " + capacity);
            WaitFor(t, .9);
            Check(!slot.Reloading && slot.Amount == capacity, "reload limit " + capacity);
        }
        for (int i = 0; i < 5; i++)
        {
            int reach = i + 3;
            foreach (double delta in new[] { -.1, .1 })
            {
                var spawn = new V(0, 0, AbilityRun.Beacons[0].Z - reach - delta);
                var blade = new Trial(tune, new Controls(), spawn);
                blade.Equip(Loadout.Configure(pack, 1, i));
                blade.Player.Aim(0, 0);
                Tap(blade, "D2", "Mouse1");
                Check(blade.Powers.Score == (delta < 0 ? 18 : 0) && blade.Body.Remaining == 1000 - reach,
                    "blade cost and reach " + reach + " at offset " + delta);
            }
        }
        int both = Loadout.Replace(Loadout.Replace(pack, 0, Ability.MachineGun), 3, Ability.Blade);
        both = Loadout.Configure(Loadout.Configure(both, 1, 1), 3, 4);
        both = Loadout.Configure(Loadout.Configure(both, 0, 3), 4, 2);
        t.Equip(both);
        t.Reset();
        var slots = t.Powers.Slots;
        Check(slots[0].Amount == 80 && slots[4].Amount == 60 && slots[1].Def.Range == 4 && slots[3].Def.Range == 7,
            "both hands preserve independent settings on reset");
        t.Body.Spend(t.Body.Remaining - 6);
        Tap(t, "Mouse2");
        Check(t.Body.Remaining == 6 && t.Powers.Hands[1].Serial == 0, "long blade requires full cost");
        t.Equip(pack);
        t.Player.Aim(-.11, .17);
        Tap(t, "D3", "Mouse1");
        Check(t.Powers.Score == 34, "shoulder view origin");
        Check(t.Powers.Hands[0].Hit == ImpactKind.Beacon, "shoulder shot has a world effect");
        WaitFor(t, 1.1);
        t.Keyboard.Press("Mouse2", t.Bindings);
        Tap(t, "Mouse1");
        Check(t.InScope && (t.ViewOrigin - t.Player.Eye).Length == 0 && t.Powers.Score == 34,
            "scope hit test starts at eye without shoulder offset");
        Check(t.Powers.Hands[0].Hit == ImpactKind.None, "scope miss clears the previous effect");
    }

    static Trial[] CityPlayers(int count)
    {
        var m = new CityMatch(177, (1 << count) - 1);
        var players = new Trial[count];
        for (int i = 0; i < count; i++)
        {
            players[i] = Game();
            players[i].JoinField(players);
            players[i].SetMatch(m, i);
        }
        return players;
    }

    static bool WalkTo(Trial player, bool alongX, double target)
    {
        var m = player.Player;
        for (int i = 0; i < 350; i++)
        {
            double left = target - (alongX ? m.Position.X : m.Position.Z);
            if (Math.Abs(left) < .035) return m.Grounded;
            m.Aim(alongX ? Math.Sign(left)*Math.PI/2 : left > 0 ? 0 : Math.PI, 0);
            player.Advance(Motor.Step, new InputFrame { Forward = 1 });
        }
        return false;
    }

    static bool Stairs(Trial player, Building b)
    {
        var m = player.Player;
        m.ApplyPose(new V(b.X,0,b.Z-10), default(V), 0, true, false, false);
        if (!WalkTo(player,false,b.Z-4.6)) return false;
        for (int f = 0; f < b.Floors; f++)
        {
            double landing = b.Z+4.6*b.Direction(f);
            if (!WalkTo(player,true,b.StairX(f)) || !WalkTo(player,false,landing) ||
                !Close(m.Position.Y, (f+1)*District.Storey)) return false;
            // Detour from every landing onto its floor, including the open rooftop.
            if (!player.Match.Removed(b.FirstPanel+5*f+2) &&
                (!WalkTo(player,true,b.X) || !WalkTo(player,false,b.Z) || !WalkTo(player,false,landing))) return false;
        }
        if (!WalkTo(player,true,b.X)) return false;
        for (int f = b.Floors-1; f >= 0; f--)
            if (!WalkTo(player,true,b.StairX(f)) || !WalkTo(player,false,b.Z-4.6*b.Direction(f)) ||
                !Close(m.Position.Y, f*District.Storey)) return false;
        return WalkTo(player,true,b.X) && WalkTo(player,false,b.Z-10);
    }

    static void CityRules()
    {
        var walker = CityPlayers(2)[0];
        Check(District.Edge == 69 && District.Buildings.Length == 32 && District.Starts.Length == 36 &&
            District.Parks.Length == 4, "expanded district, parks and street spawns");
        Check(Array.TrueForAll(District.Buildings, b => Stairs(walker,b)), "walk street to roof and back in every building");
        var runner = walker.Player;
        runner.ApplyPose(new V(-55,7,-60), default(V), 0, true, false, false);
        runner.Aim(Math.PI,0);
        for (int i = 0; i < 220; i++)
            walker.Advance(Motor.Step,new InputFrame { Forward = 1, Dash = true, Jump = i == 0 });
        Check(runner.Grounded && runner.Position.Z < -68 && runner.Position.Z > -District.Edge &&
            Close(runner.Position.Y,0), "jump off roof and land inside the outer fence");
        for (int i = 0; i < District.Panels.Length; i++) walker.Match.Break(i);
        Check(Array.TrueForAll(District.Buildings, b => Stairs(walker,b)), "all roof routes survive complete panel removal");
        var replica = new CityMatch(8,3);
        var mask = (ulong[])walker.Match.Broken.Clone();
        Check(District.Panels.Length == 470 && replica.Apply(3,3,mask,false) &&
            replica.Solids.Length == District.Streets.Length, "synchronize all eight damage words");
        mask[mask.Length-1] |= 1UL << 63;
        Check(!replica.Apply(2,3,mask,false) && replica.Remaining == 3, "reject unused panel bits");
        bool safe = true, varied = false;
        for (int seed = 1; seed <= 100; seed++)
        {
            var m = new CityMatch(seed, 4095);
            for (int i = 0; i < 12; i++)
            {
                safe &= District.Free(m.Spawn(i)) && m.Survivors(m.Team(i)) == 3;
                for (int j = 0; j < i; j++) safe &= (m.Spawn(i) - m.Spawn(j)).Length > 2 * Motor.Radius;
            }
            varied |= (m.Spawn(0) - new CityMatch(1,4095).Spawn(0)).Length > 1;
        }
        Check(safe && varied, "100 randomized city layouts for four teams, no overlapping spawns");
        var p = CityPlayers(4);
        var round = p[0].Match;
        Check(!round.Contact(p[0],p[2],1000,Module.Sensor) && p[2].Body.Remaining == 1000, "friendly fire off");
        Tap(p[1],"Mouse1");
        int before = p[1].Body.Remaining;
        round.Contact(p[0],p[1],12,Module.Drive);
        Check((p[0].Impact & 7) == (byte)ImpactKind.Guard, "shield marker");
        Check(p[1].Body.Remaining == before && p[1].Powers.Slots[0].Amount == 24, "city shield absorbs contact");
        round.Contact(p[0],p[1],40,Module.Drive);
        Check(p[1].Body.Remaining < before && round.Score(0) == 0, "no score for partial contact");
        round.Contact(p[2],p[1],500,Module.Sensor);
        round.Contact(p[0],p[1],500,Module.Sensor);
        round.Tick(p);
        Check(round.Score(0) == 1 && !round.Finished, "one elimination once with assists");
        p[3].Body.Spend(p[3].Body.Remaining);
        round.Tick(p);
        Check(round.Finished && round.Score(0) == 5 && round.Score(1) == 0 && round.Rank(0) == 1, "early finish and survival, no self exit credit");
        Check(!round.Contact(p[1], p[0], 500, Module.Drive) && !round.Break(0), "frozen result");
        p = CityPlayers(2);
        round = p[0].Match;
        for (int i = 0; i < 35999; i++) round.Tick(p);
        Check(!round.Finished && round.Remaining == 1, "no early timeout");
        round.Tick(p);
        Check(round.Finished && round.Remaining == 0 && round.Score(0) == 2 && round.Rank(0) == round.Rank(1),
            "five minute timeout, tied scores and ranks");
        p = CityPlayers(2);
        round = p[0].Match;
        foreach (var player in p) player.Body.Spend(player.Body.Remaining);
        round.Tick(p);
        Check(round.Finished && round.Alive == 0 && round.Score(0) == 0 && round.Score(1) == 0, "zero teams left");
        p = CityPlayers(2);
        round = p[0].Match;
        p[0].Player.ApplyPose(new V(-59,0,-64.5), default(V), 0, true, false, false);
        p[0].Player.Aim(0,0);
        p[1].Player.ApplyPose(new V(-58.38,0,-60), default(V), 0, true, false, false);
        Tap(p[0],"Mouse2");
        Check((p[0].Impact & 7) == (byte)ImpactKind.Structure && p[0].Powers.Notice == 0, "structure marker without banner");
        Check(round.Removed(1) && p[1].Body.Remaining == 1000, "first contact removes blocking panel only");
        Check(p[0].Powers.Hands[1].Hit == ImpactKind.Structure && p[0].Powers.Hands[1].HitPoint.Z < -61,
            "building hit stays in front of the target");
        WaitFor(p[0], .7);
        Tap(p[0],"Mouse2");
        Check(p[1].Body.Remaining < 1000 && (p[0].Impact & 7) == (byte)ImpactKind.Body && p[0].Powers.Notice == 0, "action travels through the new opening");
        Check(p[0].Powers.Hands[1].Hit == ImpactKind.Body && p[0].Powers.Hands[1].HitPoint.Z > -61,
            "second shot flashes on the opponent");
        p[1].Player.ApplyPose(new V(-53,District.Storey,-55), default(V), 0, true, false, false);
        p[1].Player.Aim(0, 1.25);
        Tap(p[1],"Mouse2");
        Check(round.Removed(2) && !round.Removed(4), "independent upper floor tile hit");
        WaitFor(p[1], .85);
        Check(Close(p[1].Player.Position.Y,0), "fall through missing floor");
        p[0].SetMatch(null,0);
        p[0].SetMatch(new CityMatch(178,3),0);
        Check(Array.TrueForAll(p[0].Match.Broken, word => word == 0) && p[0].Body.Remaining == 1000 && p[0].Match.Score(0) == 0, "clean rematch");
        p = CityPlayers(4);
        round = p[0].Match;
        p[0].Player.ApplyPose(new V(0,0,-1),default(V),0,true,false,false);
        p[1].Player.ApplyPose(new V(0,0,3),default(V),0,true,false,false);
        for (int step = 0; step < tune.PracticeGraceTicks; step++)
        {
            round.PracticeStep(p[1]);
            round.Tick(p);
        }
        Check(p[1].Powers.Hands[1].Serial == 0, "no NPC shots during practice warmup");
        p = CityPlayers(4);
        round = p[0].Match;
        for (int step = 0; step < CityMatch.Duration && !round.Finished; step++)
        {
            p[0].Advance(Motor.Step);
            for (int i = 1; i < p.Length; i++) round.PracticeStep(p[i]);
            round.Tick(p);
        }
        Check(round.Finished && round.Kills[0] + round.Kills[1] > 0, "practice opponents complete a simulated match");
        p = CityPlayers(12);
        round = p[0].Match;
        for (int i=1;i<12;i++) p[i].Cpu = true;
        p[0].Player.ApplyPose(new V(0,0,-13),default(V),0,true,false,false);
        p[4].Player.ApplyPose(new V(0,0,2),default(V),0,true,false,false);
        p[0].Order = 1;
        for (int step=0;step<120;step++)
        {
            round.PracticeStep(p[4]);
            round.Tick(p);
        }
        Check(round.Leader(p[4])==p[0] && p[4].Player.Position.Z < -1, "regroup closes distance to human leader");
        p[0].Order = 2;
        bool scoped = false, blade = false, shield = false;
        for (int step=0;step<CityMatch.Duration && !round.Finished;step++)
        {
            p[0].Advance(Motor.Step);
            for (int i=1;i<12;i++)
            {
                round.PracticeStep(p[i]);
                var hand = p[i].Powers.Hands[0];
                if (hand.Serial==0) continue;
                scoped |= hand.Last==Ability.Sniper;
                blade |= hand.Last==Ability.Blade;
                shield |= hand.Last==Ability.Shield;
            }
            round.Tick(p);
        }
        Check(round.Finished && round.Teams==4 && round.Kills[0]+round.Kills[1]+round.Kills[2]+round.Kills[3]>0,
            "four team CPU battle reaches a decision with eliminations");
        Check(scoped && shield && blade, "CPU use scoped, defensive and melee abilities");
    }

    static void Main(string[] args)
    {
        tune = new Tuning(File.ReadAllText(args[0]), File.ReadAllText(args[1]));
        Movement();
        Settings();
        CourseRun();
        SoulChecks();
        Powers();
        PairedAbilities();
        EquipmentOptions();
        CityRules();
        Console.WriteLine("{0} checks passed", passed);
    }
}
