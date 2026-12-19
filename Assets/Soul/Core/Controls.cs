using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Soul
{
    // Physical key names are translated at the platform boundary.
    public enum Command
    {
        Forward, Left, Back, Right, Jump, Dash, Crouch, Menu,
        Slot1, Slot2, Slot3, Hand, UseLeft, UseRight, Reload
    }

    public sealed class Controls
    {
        public static readonly string[] Labels = {
            "前進", "左移動", "後退", "右移動", "ジャンプ", "ダッシュ", "しゃがみ", "メニュー",
            "能力枠 1", "能力枠 2", "能力枠 3", "変更する手", "左手", "右手", "リロード"
        };
        readonly string[] keys = {
            "W", "A", "S", "D", "Space", "LeftShift", "LeftCtrl", "Escape",
            "D1", "D2", "D3", "E", "Mouse1", "Mouse2", "R"
        };
        public int Sensitivity = 10;
        public bool ToggleDash, ToggleCrouch, ToggleZoom;
        public string this[Command command] { get { return keys[(int)command]; } }

        public static bool Supported(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (key.Length == 1 && key[0] >= 'A' && key[0] <= 'Z') return true;
            int n;
            if (key.Length == 2 && key[0] == 'D' && char.IsDigit(key[1])) return true;
            if (key[0] == 'F' && int.TryParse(key.Substring(1), out n) && n >= 1 && n <= 12)
                return key == "F" + n;
            switch (key)
            {
                case "LeftShift": case "RightShift": case "LeftCtrl": case "RightCtrl":
                case "LeftAlt": case "RightAlt": case "Space": case "Escape": case "Tab":
                case "Left": case "Right": case "Up": case "Down": case "Enter": case "Back":
                case "Home": case "End": case "Delete": case "Insert": case "PageUp": case "PageDown":
                case "Mouse1": case "Mouse2": case "Mouse3": case "Mouse4": case "Mouse5":
                    return true;
                default: return false;
            }
        }

        public static string Caption(string key)
        {
            if (key.Length == 2 && key[0] == 'D') return key.Substring(1);
            switch (key)
            {
                case "Escape": return "Esc";
                case "LeftCtrl": return "L Ctrl";
                case "LeftShift": return "L Shift";
                case "RightCtrl": return "R Ctrl";
                case "RightShift": return "R Shift";
                case "Mouse1": return "左クリック";
                case "Mouse2": return "右クリック";
                default: return key;
            }
        }

        public string Label(Command command) { return Caption(this[command]); }

        // Swapping keeps all commands accessible, including the menu.
        public void Bind(Command command, string key)
        {
            if (!Supported(key)) throw new ArgumentException("Unsupported key");
            int other = Array.IndexOf(keys, key);
            if (other >= 0) keys[other] = this[command];
            keys[(int)command] = key;
        }

        public string Serialize()
        {
            return "1|" + Sensitivity + "|" + ToggleDash + "|" + ToggleCrouch + "|" + string.Join("|", keys) + "|" + ToggleZoom;
        }

        public static Controls Parse(string data)
        {
            var result = new Controls();
            if (string.IsNullOrWhiteSpace(data)) return result;
            var parts = data.Trim().Split('|');
            int legacy = result.keys.Length + 4;
            if ((parts.Length != legacy && (parts.Length != legacy + 1 || !bool.TryParse(parts[legacy], out result.ToggleZoom))) ||
                parts[0] != "1" ||
                !int.TryParse(parts[1], out result.Sensitivity) || result.Sensitivity < 1 || result.Sensitivity > 30 ||
                !bool.TryParse(parts[2], out result.ToggleDash) || !bool.TryParse(parts[3], out result.ToggleCrouch))
                return new Controls();

            var seen = new HashSet<string>();
            for (int i = 0; i < result.keys.Length; i++)
            {
                string key = parts[i + 4];
                if (!Supported(key) || !seen.Add(key)) return new Controls();
                result.keys[i] = key;
            }
            return result;
        }
    }

    public sealed class Tuning
    {
        public readonly SoulRules Soul;
        public readonly int ContactLoss, PracticeGraceTicks;
        public readonly AbilityBook Abilities;
        public readonly double Walk, Dash, Crouch, Jump, Gravity, CameraDistance, FieldOfView, ScopeZoom;

        public Tuning(string source, string abilities)
        {
            Abilities = new AbilityBook(abilities);
            var values = new Dictionary<string, double>();
            foreach (string raw in source.Split('\n'))
            {
                string line = raw.Trim();
                if (line == "" || line.StartsWith("#")) continue;
                string[] pair = line.Split('=');
                double number;
                if (pair.Length != 2 || !double.TryParse(pair[1], NumberStyles.Float,
                    CultureInfo.InvariantCulture, out number) || !(number > 0) || double.IsInfinity(number))
                    throw new InvalidDataException(line);
                values.Add(pair[0].Trim(), number);
            }
            Soul = new SoulRules(values);
            ContactLoss = (int)values["contactLoss"];
            double grace = values["practiceGraceSeconds"];
            if (grace > 10) throw new InvalidDataException("Invalid practice warmup");
            PracticeGraceTicks = (int)Math.Ceiling(grace / Motor.Step);
            if (ContactLoss < 1 || ContactLoss > 100) throw new InvalidDataException("Invalid contact loss");
            Walk = values["walk"];
            Dash = values["dash"];
            Crouch = values["crouch"];
            Jump = values["jump"];
            Gravity = values["gravity"];
            CameraDistance = values["cameraDistance"];
            FieldOfView = values["fieldOfView"];
            ScopeZoom = values["scopeZoom"];
            if (ScopeZoom <= 1 || ScopeZoom > 10 || Crouch > Walk || Walk > Dash || Dash > 25 || Gravity > 100 || Jump > 6 ||
                FieldOfView < 30 || FieldOfView > 110 || CameraDistance < 1 || CameraDistance > 10)
                throw new InvalidDataException("Movement values outside the supported range.");
        }
    }

    public struct InputFrame
    {
        public int Side, Forward;
        public bool Jump, Dash, Crouch;
        public byte Actions, Held;
        public bool Cancel, ToggleZoom;
        public int RightClicks;
    }

    public sealed class KeyboardState
    {
        readonly HashSet<string> held = new HashSet<string>();
        bool jump, dash, crouch;
        byte actions;
        int rightClicks;

        public void Press(string key, Controls controls)
        {
            if (!held.Add(key)) return;
            for (int i = 0; i < 7; i++)
                if (key == controls[Command.Slot1 + i]) actions |= (byte)(1 << i);
            if (key == controls[Command.UseRight]) rightClicks++;
            if (key == controls[Command.Jump]) jump = true;
            if (key == controls[Command.Dash]) dash = !dash;
            if (key == controls[Command.Crouch]) crouch = !crouch;
        }

        public void Release(string key) { held.Remove(key); }

        public void Clear()
        {
            held.Clear();
            actions = 0;
            rightClicks = 0;
            jump = dash = crouch = false;
        }

        public InputFrame Consume(Controls c)
        {
            var input = new InputFrame {
                Actions = actions, RightClicks = rightClicks, ToggleZoom = c.ToggleZoom,
                Held = (byte)((held.Contains(c[Command.UseLeft]) ? 1 : 0) | (held.Contains(c[Command.UseRight]) ? 2 : 0)),
                Side = (held.Contains(c[Command.Right]) ? 1 : 0) - (held.Contains(c[Command.Left]) ? 1 : 0),
                Forward = (held.Contains(c[Command.Forward]) ? 1 : 0) - (held.Contains(c[Command.Back]) ? 1 : 0),
                Dash = c.ToggleDash ? dash : held.Contains(c[Command.Dash]),
                Crouch = c.ToggleCrouch ? crouch : held.Contains(c[Command.Crouch]),
                Jump = jump
            };
            jump = false;
            actions = 0;
            rightClicks = 0;
            return input;
        }
    }
}
