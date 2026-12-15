using UnityEngine;

namespace Soul
{
    sealed partial class CourseHud
    {
        public const string EquipmentKey = "soul.equipment.v1";
        public bool Equipping { get; private set; }
        int draft, socket;
        string gearMessage = "";
        static readonly string[] Instructions = {
            "耐久が尽きるまで反動を吸収。枠を替えると解除。",
            "近くの光球を広い弧で捉える。",
            "片手は出力 1。両手で選ぶと威力とサイズを調整可能。",
            "平らな地面に設置。移動とエネルギーを遮る。",
            "使うたびに幅広い弧と細長い形に変化。",
            "左右の同じ番号に装備。左手で発射、右手でズーム。",
            "押している間、連続発動。使い切ったら再装填。"
        };
        static readonly string[] Notices = { "", "再使用までお待ちください", "残量 0   /   リロードしてください",
            "平らで開けた場所に設置できます", "リロードできません", "魂が足りません",
            "光球に命中", "反動をシールドで吸収", "反動   /   駆動の耐久が低下", "壁に命中",
            "左右の同じ番号に装備して選択してください" };
        static Rect Socket(int i) => new(184 + i / 3 * 194, 222 + i % 3 * 87, 182, 75);
        static Rect Catalog(int i) => new(592, 172 + 48 * i, 504, 43);
        static readonly Rect ApplyGear = new(788, 583, 308, 53);
        static readonly Rect CancelGear = new(184, 583, 182, 53);

        internal void OpenEquipment()
        {
            Equipping = true;
            draft = trial.Powers.Layout;
            socket = trial.Powers.Focus * 3 + trial.Powers.Hands[trial.Powers.Focus].Selected;
            gearMessage = "";
        }

        public void EquipmentInput(string key)
        {
            UpdateLayout();
            bool click = key == "Mouse1";
            if (key == "Escape" || (click && CancelGear.Contains(mouse))) { Equipping = false; return; }
            if (!click) return;
            for (int i = 0; i < 6; i++)
                if (Socket(i).Contains(mouse)) { socket = i; gearMessage = ""; }
            if (room.Active) return;
            if (ApplyGear.Contains(mouse))
            {
                if (draft != trial.Powers.Layout && trial.Equip(draft))
                {
                    PlayerPrefs.SetInt(EquipmentKey, draft);
                    PlayerPrefs.Save();
                }
                Equipping = false;
                return;
            }
            for (int i = 0; i < 7; i++)
            {
                if (!Catalog(i).Contains(mouse)) continue;
                draft = Loadout.Replace(draft, socket, (Ability)i);
                gearMessage = Loadout.At(draft, socket) == (Ability)i ? "" : "この手にはすでに装備しています";
            }
        }

        void EquipmentPanel()
        {
            Shade(.72f);
            RectFill(146, 49, 988, 620, Ink, .985f);
            RectFill(146, 49, 988, 5, Mint);
            Text(184, 77, 490, 50, "能力装備", 31);
            Text(184, 126, 920, 33, room.Active ? "ルーム参加中は装備を確認できます。変更するには退出してください。" :
                "変更する枠を左から選び、右の一覧で能力を指定してください。左右には同じ能力を装備できます。", 16, Muted);
            Text(184, 170, 182, 42, "左手", 19, Mint);
            Text(378, 170, 182, 42, "右手", 19, Mint);
            Ability selected = Loadout.At(draft, socket);
            Ability detail = selected;
            for (int i = 0; i < 6; i++)
            {
                Rect box = Socket(i);
                var def = trial.Tune.Abilities[Loadout.At(draft, i)];
                RectFill(box.x, box.y, box.width, box.height, i == socket ? 0x235064 : box.Contains(mouse) ? 0x294259 : Panel);
                RectFill(box.x, box.y, 4, box.height, i == socket ? Mint : def.Color);
                bool missing = def.RequiresScope && Loadout.At(draft, (i+3)%6) != def.Id;
                string category = missing ? "反対側が未装備" : def.RequiresScope ? "両手" : def.Category;
                Text(box.x+16, box.y+6, 156, 23, $"0{i%3+1}    /    {category}", 13, missing ? Orange : def.Color);
                Text(box.x+16, box.y+29, 158, 39, def.Name, 19);
            }
            for (int i = 0; i < 7; i++)
            {
                var def = trial.Tune.Abilities[(Ability)i];
                Rect rect = Catalog(i);
                bool hover = rect.Contains(mouse);
                if (hover) detail = def.Id;
                RectFill(rect.x, rect.y, rect.width, rect.height, hover || selected == def.Id ? 0x28465b : Panel);
                RectFill(rect.x, rect.y, 4, rect.height, def.Color);
                Text(610, rect.y, 156, 43, def.Name, 17, def.Color);
                Text(770, rect.y, 120, 43, def.Category, 14, Muted);
                Text(878, rect.y, 110, 43, def.Id == Ability.SoulOrb ? $"魂 {def.Cost}～{def.Cost*3}" : $"魂 {def.Cost}", 15);
                bool taken = Loadout.Replace(draft, socket, def.Id) == draft;
                Text(982, rect.y, 96, 43, selected == def.Id ? "選択中" : taken ? "装備済" : "", 14, Mint, TextAnchor.MiddleRight);
            }
            var spec = trial.Tune.Abilities[detail];
            Text(184, 508, 395, 55, gearMessage == "" ? spec.Name + "    /    " + spec.Animation : gearMessage,
                17, gearMessage == "" ? spec.Color : Orange);
            Text(592, 509, 510, 28, Instructions[(int)detail], 15);
            string extra = spec.Capacity > 0 ? $"容量 {spec.Capacity}    装填 {spec.Reload:0.##} 秒" :
                spec.Durability > 0 ? $"耐久 {spec.Durability}    持続 {spec.Duration:0.##} 秒" : $"効果 {spec.Effect}";
            Text(592, 538, 510, 26, $"{extra}      再使用 {spec.Delay:0.##} 秒", 14, Muted);
            Button(CancelGear, "設定に戻る", false, 17);
            if (!room.Active)
            {
                Text(390, 582, 380, 54, "変更を反映すると走行をリセットします", 15, Muted);
                Button(ApplyGear, "装備を反映", true, 18);
            }
        }

        string SlotStatus(int index, bool chosen)
        {
            var run = trial.Powers;
            var slot = run.Slots[index];
            if (slot.Def.RequiresScope)
            {
                if (slot != run.Slots[(index+3)%6]) return "同番号に装備";
                if (chosen && !run.Scoped) return "番号で両手選択";
            }
            if (chosen && run.DualOrb && index >= 3) return run.OutputStep == 0 ? "出力を選択" : $"出力 {run.Output} / 3";
            if (slot.Active) return $"耐久 {slot.Amount}   {slot.Wait:0.0}s";
            if (slot.Wait > 0) return (slot.Reloading ? "装填 " : "待機 ") + $"{slot.Wait:0.0}s";
            if (slot.Def.Capacity > 0 && slot.Amount == 0) return "要リロード";
            int cost = slot.Def.Cost * (chosen && run.DualOrb ? run.Output : 1);
            if (cost > trial.Body.Remaining) return "魂不足";
            if (chosen && run.DualOrb) return $"出力 {run.Output}   魂 {cost}";
            return slot.Def.Capacity > 0 ? $"{slot.Amount} / {slot.Def.Capacity}" : $"使用可   {slot.Def.Cost}";
        }

        void AbilityOverlay()
        {
            if (trial.Body.Out) return;
            var run = trial.Powers;
            var c = trial.Bindings;
            if (run.Zoomed)
            {
                for (int i = -5; i <= 5; i++)
                {
                    if (i == 0) continue;
                    float size = i % 5 == 0 ? 16 : 7;
                    RectFill(640 + i*24, 360-size/2, 1, size, Mint);
                    RectFill(640-size/2, 360+i*24, size, 1, Mint);
                }
            }
            for (int h = 0; h < 2; h++)
            {
                float x = 274 + h * 374;
                bool focus = h == run.Focus;
                var hand = run.Hands[h];
                RectFill(x, 506, 358, 101, Ink, .94f);
                RectFill(x, 506, 358, 3, focus ? Mint : 0x40536a);
                string action = h == 0 ? "左手" : "右手";
                if (run.Scoped) action = h == 0 ? "発射" : run.Zoomed ? "拡大中" : "ズーム";
                if (run.DualOrb) action = h == 0 ? "発射" : "出力変更";
                string side = action + "  /  " + c.Label(h == 0 ? Command.UseLeft : Command.UseRight);
                Text(x+11, 509, 148, 34, side, 14, focus ? Mint : Paper);
                Text(x+150, 509, 196, 34, focus ? $"変更中  [{c.Label(Command.Hand)}]   装填  [{c.Label(Command.Reload)}]" : "", 13, Mint, TextAnchor.MiddleRight);
                for (int i = 0; i < 3; i++)
                {
                    var slot = run.Slots[h*3+i];
                    float a = x+6+116*i;
                    bool chosen = hand.Selected == i;
                    RectFill(a, 543, 113, 57, chosen ? 0x29495e : Panel);
                    if (chosen) RectFill(a, 597, 113, 3, slot.Def.Color);
                    Text(a, 544, 113, 28, c.Label(Command.Slot1+i) + "  " + slot.Def.Name, 13, chosen ? slot.Def.Color : Paper, TextAnchor.MiddleCenter);
                    string state = SlotStatus(h*3+i, chosen);
                    Text(a, 570, 113, 23, state, 12, chosen ? Paper : Muted, TextAnchor.MiddleCenter);
                }
            }
            RectFill(32, 182, 256, 34, Ink, .9f);
            Text(46, 182, 236, 34, $"光球   {run.Score} pt      反動   {run.Hits} / 3", 15, Mint);
            if (run.NoticeTime > 0)
            {
                RectFill(467, 451, 346, 39, Ink, .94f);
                Text(467, 451, 346, 39, Notices[run.Notice], 15, run.Notice == 6 || run.Notice == 7 ? Mint : Orange, TextAnchor.MiddleCenter);
            }
        }
    }
}
