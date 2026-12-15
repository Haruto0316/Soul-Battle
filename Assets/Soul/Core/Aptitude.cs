using System;
using System.Collections.Generic;
using System.IO;

namespace Soul
{
    public enum Passive { None, Map, Awareness }
    public enum Module { Drive, Lift, Sensor }

    public sealed class SoulRules
    {
        public readonly int SoulStep;
        public readonly double SpeedStep, ViewStep, JumpStep, BrokenSpeed, BrokenJump, BrokenView;
        readonly int[] durability;
        readonly double[] loss;

        static int Whole(double value)
        {
            if (value > 10000 || value != Math.Floor(value)) throw new InvalidDataException("Invalid integer setting");
            return (int)value;
        }

        public SoulRules(Dictionary<string, double> values)
        {
            SoulStep = Whole(values["soulStep"]);
            SpeedStep = values["speedStep"];
            ViewStep = values["viewStep"];
            JumpStep = values["jumpStep"];
            BrokenSpeed = values["brokenSpeed"];
            BrokenJump = values["brokenJump"];
            BrokenView = values["brokenView"];
            if (SoulStep >= Aptitude.BaseSoul || SpeedStep >= 1 || JumpStep >= 1 || ViewStep > 20 ||
                BrokenSpeed > 1 || BrokenJump > 1 || BrokenView > 1)
                throw new InvalidDataException("Invalid aptitude settings");
            durability = new[] { Whole(values["driveDurability"]), Whole(values["liftDurability"]), Whole(values["sensorDurability"]) };
            loss = new[] { values["driveLoss"], values["liftLoss"], values["sensorLoss"] };
            foreach (double coefficient in loss)
                if (coefficient > 500) throw new InvalidDataException("Invalid soul loss");
        }

        public int Durability(Module part) { return durability[(int)part]; }
        public double Loss(Module part) { return loss[(int)part]; }
    }

    // Four allocations start one point below base. The final point buys a passive or extra capacity.
    public sealed class Aptitude
    {
        public const int BaseSoul = 1000, MaxSoul = 5000;
        public const int Patterns = 243;
        public readonly byte Code;
        public readonly Passive Ability;
        public readonly int Maximum;
        public readonly double SpeedFactor, JumpHeight, ViewAngle;

        public static int Stat(int question, int choice) { return (question + choice) % 4; }

        public static byte Encode(int[] answers)
        {
            if (answers == null || answers.Length != 5) throw new ArgumentException("Five answers required");
            int value = 0;
            foreach (int answer in answers)
            {
                if (answer < 0 || answer > 2) throw new ArgumentOutOfRangeException("answers");
                value = value * 3 + answer;
            }
            return (byte)(value + 1);
        }

        public Aptitude(Tuning tune, byte code)
        {
            if (code > Patterns) throw new ArgumentOutOfRangeException("code");
            Code = code;
            int[] points = new int[4];
            if (code != 0)
            {
                int n = code - 1;
                Ability = (Passive)(n % 3);
                for (int i = 3; i >= 0; i--)
                {
                    n /= 3;
                    points[i]--;
                    points[Stat(i, n % 3)]++;
                }
                if (Ability == Passive.None) points[0]++;
            }
            Maximum = Limit(BaseSoul + points[0] * tune.Soul.SoulStep);
            SpeedFactor = 1 + points[1] * tune.Soul.SpeedStep;
            ViewAngle = Math.Max(30, Math.Min(110, tune.FieldOfView + points[2] * tune.Soul.ViewStep));
            JumpHeight = Math.Max(.1, tune.Jump + points[3] * tune.Soul.JumpStep);
        }

        public static int Limit(int value) { return Math.Max(0, Math.Min(MaxSoul, value)); }
    }

    public sealed class VirtualBody
    {
        public readonly Aptitude Profile;
        public readonly SoulRules Rules;
        readonly int[] integrity = new int[3];
        public int Remaining { get; private set; }
        public bool Out { get { return Remaining == 0; } }

        public VirtualBody(Tuning tune, Aptitude profile)
        {
            Profile = profile;
            Rules = tune.Soul;
            Remaining = profile.Maximum;
            for (int i = 0; i < integrity.Length; i++) integrity[i] = Rules.Durability((Module)i);
        }

        public int Integrity(Module part) { return integrity[(int)part]; }
        public double SpeedFactor { get { return Profile.SpeedFactor * (integrity[0] == 0 ? Rules.BrokenSpeed : 1); } }
        public double JumpHeight { get { return Profile.JumpHeight * (integrity[1] == 0 ? Rules.BrokenJump : 1); } }
        public double ViewAngle { get { return Profile.ViewAngle * (integrity[2] == 0 ? Rules.BrokenView : 1); } }

        public bool Spend(int cost)
        {
            if (cost <= 0 || cost > Remaining) return false;
            Remaining -= cost;
            return true;
        }

        public void Damage(Module part, int amount)
        {
            if (Out || amount <= 0) return;
            int before = Integrity(part);
            int after = Math.Max(0, before - amount);
            integrity[(int)part] = after;
            // Round accumulated loss so splitting an impact does not change its cost.
            int max = Rules.Durability(part);
            double rate = Rules.Loss(part);
            int cost = (int)Math.Round((max - after) * rate) - (int)Math.Round((max - before) * rate);
            Remaining = Math.Max(0, Remaining - cost);
        }

        public bool ApplySnapshot(int soul, int drive, int lift, int sensor)
        {
            if (soul < 0 || soul > Profile.Maximum || drive < 0 || drive > Rules.Durability(Module.Drive) ||
                lift < 0 || lift > Rules.Durability(Module.Lift) || sensor < 0 || sensor > Rules.Durability(Module.Sensor))
                return false;
            Remaining = soul;
            integrity[0] = drive;
            integrity[1] = lift;
            integrity[2] = sensor;
            return true;
        }
    }
}
