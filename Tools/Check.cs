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
        c.ToggleCrouch = c.ToggleDash = true;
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
        Check(Aptitude.Limit(-1) == 0 && Aptitude.Limit(0) == 0 && Aptitude.Limit(100) == 100 &&
            Aptitude.Limit(500) == 500 && Aptitude.Limit(501) == 500, "soul limits");
        bool budget = true;
        for (int code = 1; code <= Aptitude.Patterns; code++)
        {
            var p = new Aptitude(tune, (byte)code);
            double total = (p.Maximum - 100.0) / tune.Soul.SoulStep + (p.SpeedFactor - 1) / tune.Soul.SpeedStep +
                (p.ViewAngle - tune.FieldOfView) / tune.Soul.ViewStep + (p.JumpHeight - tune.Jump) / tune.Soul.JumpStep;
            budget &= Enum.IsDefined(typeof(Passive), p.Ability) && Close(total, p.Ability == Passive.None ? 1 : 0);
        }
        Check(budget, "equal budget for all 243 profiles");
        var t = Game();
        t.Diagnose(Aptitude.Encode(new[] { 1, 0, 0, 0, 2 }));
        Check(t.Body.Remaining < 100 && t.Profile.Ability == Passive.Awareness, "tradeoff and awareness");
        Hold(t, "W", 120);
        Check(t.Player.Position.Z > tune.Walk, "speed bonus affects movement");
        bool locked = false;
        try { t.Diagnose(1); } catch (InvalidOperationException) { locked = true; }
        Check(locked, "locked diagnosis");
        var b = t.Body;
        Check(!b.Spend(-1) && !b.Spend(501) && b.Spend(10) &&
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

    static void Main(string[] args)
    {
        tune = new Tuning(File.ReadAllText(args[0]));
        Movement();
        Settings();
        CourseRun();
        SoulChecks();
        Console.WriteLine("{0} checks passed", passed);
    }
}
