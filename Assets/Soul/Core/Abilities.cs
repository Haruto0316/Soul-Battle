using System;
using System.Globalization;
using System.IO;

namespace Soul
{
    public enum Ability { Shield, Blade, SoulOrb, Wall, Scorpion, Sniper, MachineGun }

    public sealed class AbilityDef
    {
        public readonly Ability Id;
        public readonly bool RequiresScope;
        public readonly string Name, Category, Animation;
        public readonly int Cost, Effect, Durability, Capacity, Color, Tone;
        public readonly double Range, Duration, Delay, Reload;

        static double Number(string s, double limit)
        {
            double n = double.Parse(s, CultureInfo.InvariantCulture);
            if (!(n >= 0 && n <= limit)) throw new InvalidDataException(s);
            return n;
        }

        public AbilityDef(string line, int option = 0)
        {
            var a = line.Split('|');
            RequiresScope = a.Length == 15 && a[14] == "scope";
            if (a.Length != 14 && !RequiresScope) throw new InvalidDataException(line);
            Id = (Ability)Enum.Parse(typeof(Ability), a[0]);
            // Each comma-separated column supplies one value per equipment option.
            for (int i = 3; i <= 10; i++)
            {
                var choices = a[i].Split(',');
                if (choices.Length == 1) continue;
                if (choices.Length != Loadout.Options(Id)) throw new InvalidDataException(line);
                a[i] = choices[option];
            }
            Name = a[1];
            Category = a[2];
            Cost = (int)Number(a[3], 500);
            Effect = (int)Number(a[4], 500);
            Range = Number(a[5], 80);
            Durability = (int)Number(a[6], 255);
            Duration = Number(a[7], 12);
            Delay = Number(a[8], 12);
            Capacity = (int)Number(a[9], 255);
            Reload = Number(a[10], 12);
            Animation = a[11];
            Color = Convert.ToInt32(a[12], 16);
            Tone = (int)Number(a[13], 4000);
            if (Cost == 0 || Duration == 0 || Delay == 0 || (Capacity > 0) != (Reload > 0) ||
                (Id == Ability.Shield || Id == Ability.Wall) != (Durability > 0) ||
                (Id != Ability.Shield && Range == 0)) throw new InvalidDataException(line);
        }
    }

    public sealed class AbilityBook
    {
        readonly AbilityDef[][] definitions = new AbilityDef[7][];
        public AbilityDef this[Ability id, int option = 0] { get { return definitions[(int)id][option]; } }
        public AbilityDef Equipped(int layout, int index)
        {
            return this[Loadout.At(layout, index), Loadout.Option(layout, index)];
        }

        public AbilityBook(string source)
        {
            foreach (string raw in source.Split('\n'))
            {
                string line = raw.Trim();
                if (line == "" || line.StartsWith("#")) continue;
                var def = new AbilityDef(line, 0);
                int i = (int)def.Id;
                if (i < 0 || i >= definitions.Length || definitions[i] != null) throw new InvalidDataException(line);
                var variants = new AbilityDef[Loadout.Options(def.Id)];
                variants[0] = def;
                for (int j = 1; j < variants.Length; j++) variants[j] = new AbilityDef(line, j);
                definitions[i] = variants;
            }
            if (Array.IndexOf(definitions, null) >= 0) throw new InvalidDataException("Missing ability");
        }
    }

    // Six 3-bit IDs, followed by 5 bits per hand (blade 3, machine gun 2).
    // Each hand can equip a given ability only once. Legacy layouts default to option 0.
    public static class Loadout
    {
        public const int Initial = 0 | (1 << 3) | (5 << 6) | (2 << 9) | (6 << 12) | (5 << 15);
        public static Ability At(int packed, int index) { return (Ability)((packed >> (3 * index)) & 7); }
        public static int Options(Ability id) { return id == Ability.Blade ? 5 : id == Ability.MachineGun ? 4 : 1; }
        static int Shift(int hand, Ability id) { return 18 + 5 * hand + (id == Ability.MachineGun ? 3 : 0); }
        static int Mask(Ability id) { return id == Ability.Blade ? 7 : id == Ability.MachineGun ? 3 : 0; }

        public static int Option(int packed, int index)
        {
            var id = At(packed, index);
            return (packed >> Shift(index / 3, id)) & Mask(id);
        }

        public static int Configure(int packed, int index, int option)
        {
            if (index < 0 || index >= 6) return packed;
            var id = At(packed, index);
            if (option < 0 || option >= Options(id)) return packed;
            int shift = Shift(index / 3, id);
            return (packed & ~(Mask(id) << shift)) | (option << shift);
        }

        public static bool Valid(int packed)
        {
            if (packed < 0 || packed >= 1 << 28) return false;
            for (int hand = 0; hand < 2; hand++)
            {
                if (((packed >> Shift(hand, Ability.Blade)) & Mask(Ability.Blade)) >= Options(Ability.Blade)) return false;
                int seen = 0;
                for (int i = 0; i < 3; i++)
                {
                    int id = (int)At(packed, hand * 3 + i);
                    if (id > 6 || (seen & (1 << id)) != 0) return false;
                    seen |= 1 << id;
                }
            }
            return true;
        }

        public static int Replace(int packed, int index, Ability id)
        {
            if (index < 0 || index >= 6 || (uint)id > 6) return packed;
            int shift = 3 * index;
            int next = (packed & ~(7 << shift)) | ((int)id << shift);
            return Valid(next) ? next : packed;
        }
    }

    public sealed class AbilitySlot
    {
        public readonly AbilityDef Def;
        public double Wait;
        public int Amount;
        public bool Reloading;
        public bool Active { get { return Def.Durability > 0 && Amount > 0; } }

        public AbilitySlot(AbilityDef def) { Def = def; Amount = def.Capacity; }

        public void End()
        {
            Amount = 0;
            Wait = Def.Delay;
        }

        public int Absorb(int value)
        {
            int used = Math.Min(Amount, value);
            Amount -= used;
            if (Amount == 0) End();
            return value - used;
        }

        public void Advance()
        {
            if (Wait <= 0) return;
            Wait = Math.Max(0, Wait - Motor.Step);
            if (Wait > 1e-8) return;
            Wait = 0;
            if (Active) End();
            if (Reloading) { Amount = Def.Capacity; Reloading = false; }
        }
    }

    public sealed class HandState
    {
        public int Selected;
        public bool Repeating, Wide;
        public byte Serial;
        public Ability Last;
        public int Power;
        public double Distance;
        // Local visual feedback for this cast. Never inferred from beam length.
        public ImpactKind Hit;
        public V HitPoint;
        public Block Barrier;

        public void Cancel() { Repeating = false; }
    }
}
