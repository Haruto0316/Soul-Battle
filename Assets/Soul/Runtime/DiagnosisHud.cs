using UnityEngine;

namespace Soul
{
    sealed partial class CourseHud
    {
        // Each pair shares the same three stat choices. Vary wording without varying the budget.
        static readonly string[,] Prompts =
        {
            { "遠い島への航海。最初に準備するのは？", "十分な食料と水", "追い風をつかむ帆", "遠くまで見渡せる望遠鏡" },
            { "旅立ちの朝、ひとつだけ持っていくなら？", "長持ちする予備の電源", "走りやすい軽い靴", "広い範囲を映せるカメラ" },
            { "新しい街に着いたら、まず何をする？", "気の向くままに駆け出す", "広場で人の流れを観察する", "一番高い屋上へ登る" },
            { "海辺の休日。どこで遊びたい？", "風を切って走れる砂浜", "海を一望できる展望台", "高く跳べるトランポリン" },
            { "霧が晴れた瞬間、どう動く？", "周囲をぐるりと見渡す", "岩から岩へ飛び移る", "次の霧に備えて力を温存する" },
            { "道に迷った仲間をどう助ける？", "目印になりそうな建物を探す", "塀を越えて迎えに行く", "合流まで待てるよう物資を届ける" },
            { "夕暮れの港。帰り道はどう選ぶ？", "段差を跳び越える近道", "疲れにくい平らな道", "全力で走れる一本道" },
            { "リレーで自分が担当したいのは？", "障害物の多い区間", "粘り強さが必要な長い区間", "最後に加速する区間" },
            { "探索チームで得意になりたいことは？", "最後まで余力を残す", "仲間と自分の位置を把握する", "誰かの視線に気づく" },
            { "未知の島。頼りにしたいのは？", "尽きにくいエネルギー", "位置がわかる地図", "見られていると気づく直感" }
        };
        static readonly string[] Stats = { "最大魂量", "移動速度", "視野角", "ジャンプ高" };
        static readonly string[] Benefits = { "追加の最大魂量", "マップ認識", "視線感知" };
        static readonly string[] Effects = { "パッシブなし  /  最大魂量にもう 1 ポイント",
            "コースと参加者の位置をミニマップに表示", "他の参加者の画面に映ると通知" };
        static readonly string[] PartsLabel = { "駆動", "跳躍", "センサー" };
        const string HintKey = "soul.hints";
        readonly int[] choices = new int[5];
        readonly int variants = Random.Range(0, 32);
        bool hints = PlayerPrefs.GetInt(HintKey, 1) != 0;
        int question;
        Aptitude result;
        public bool Inspecting { get; private set; }
        static readonly Rect HintToggle = new(482, 89, 202, 38);
        static readonly Rect Start = new(108, 536, 576, 62);
        static Rect Option(int index) => new(108, 256 + index * 90, 576, 76);
        static Rect DamageButton(int i) => new(772, 299 + i * 51, 178, 40);
        static readonly Rect Spend = new(330, 466, 297, 46);
        static readonly Rect Drain = new(642, 466, 308, 46);
        static readonly Rect Return = new(330, 550, 297, 49);
        static readonly Rect ResetRun = new(642, 550, 308, 49);

        void ToggleHints()
        {
            hints = !hints;
            PlayerPrefs.SetInt(HintKey, hints ? 1 : 0);
            PlayerPrefs.Save();
        }

        public byte Answer(string key)
        {
            UpdateLayout();
            bool click = key == "Mouse1";
            if (click && new Rect(108, 611, 100, 36).Contains(mouse)) { Quit(); return 0; }
            if (result != null)
                return key == "Enter" || (click && Start.Contains(mouse)) ? result.Code : (byte)0;
            if (key == "H" || (click && HintToggle.Contains(mouse))) ToggleHints();
            for (int i = 0; i < 3; i++)
            {
                if (key != "D" + (i + 1) && !(click && Option(i).Contains(mouse))) continue;
                choices[question++] = i;
                if (question == 5) result = new Aptitude(trial.Tune, Aptitude.Encode(choices));
                break;
            }
            return 0;
        }

        void Shade(float alpha) => RectFill(-left / scale, -top / scale, Screen.width / scale, Screen.height / scale, 0x061120, alpha);

        void Questionnaire()
        {
            Shade(.22f);
            RectFill(70, 58, 652, 604, Ink, .975f);
            RectFill(70, 58, 652, 5, Mint);
            Text(108, 86, 360, 40, "BAY  07     /     SOUL    PROFILE", 15, Mint);
            Text(108, 611, 100, 36, "終了", 15, Muted);
            if (result != null)
            {
                Text(108, 131, 580, 62, "あなたの魂適性", 34);
                Text(108, 191, 576, 33, "次の起動まで、この配分でプレイします。", 16, Muted);
                Metrics(result, 108, 240);
                Text(108, 419, 570, 41, Benefits[(int)result.Ability], 22, Mint);
                Text(108, 462, 570, 38, Effects[(int)result.Ability], 17);
                Button(Start,trial.TutorialDone ? "ホームへ      /      Enter" : "チュートリアルへ      /      Enter",true,20);
                return;
            }
            Button(HintToggle, "ヒント   " + (hints ? "ON" : "OFF") + "    /    H", false, 15);
            Text(108, 129, 350, 53, "魂適性診断", 31);
            Text(484, 134, 200, 43, $"0{question+1}    /    05", 19, Mint, TextAnchor.MiddleRight);
            for (int i = 0; i < 5; i++)
                RectFill(108 + 116 * i, 188, 112, 4, i < question ? Mint : i == question ? Orange : 0x30435c);
            int row = 2 * question + ((variants >> question) & 1);
            Text(108, 201, 585, 49, Prompts[row, 0], 22);
            for (int i = 0; i < 3; i++)
            {
                Rect area = Option(i);
                bool hover = area.Contains(mouse);
                RectFill(area.x, area.y, area.width, area.height, hover ? 0x214459 : Panel);
                RectFill(area.x, area.y, 4, area.height, hover ? Mint : 0x415b78);
                Text(128, area.y, 49, 76, "0" + (i+1), 20, Mint);
                Text(186, area.y, 485, hints ? 49 : 76, Prompts[row, i+1], 19);
                string bonus = question == 4 ? Benefits[i] : Stats[Aptitude.Stat(question, i)] + "  +1";
                if (hints) Text(186, area.y + 40, 480, 30, bonus, 14, Mint);
            }
            Text(108, 539, 580, 30, "クリックまたは数字の 1 ～ 3 で選択", 17);
            Text(108, 572, 580, 30, "回答はゲーム内の性能配分だけに使います。", 15, Muted);
        }

        void Metrics(Aptitude p, float x, float y)
        {
            string[] values = { p.Maximum.ToString(), $"{trial.Tune.Walk * p.SpeedFactor:F2} m/s",
                $"{p.ViewAngle:F0}°", $"{p.JumpHeight:F2} m" };
            for (int i = 0; i < 4; i++)
            {
                float a = x + i % 2 * 294, b = y + i / 2 * 81;
                RectFill(a, b, 282, 72, Panel);
                Text(a + 15, b, 105, 72, Stats[i], 15, Muted);
                Text(a + 105, b, 160, 72, values[i], 21, Paper, TextAnchor.MiddleRight);
            }
        }

        public void InspectInput(string key)
        {
            UpdateLayout();
            if (key == "Escape" || (key == "Mouse1" && Return.Contains(mouse))) { Inspecting = false; return; }
            if (key == "H" || (key == "Mouse1" && new Rect(766, 106, 184, 38).Contains(mouse)))
            {
                ToggleHints();
                return;
            }
            if (key != "Mouse1") return;
            if (room.Match == null && ResetRun.Contains(mouse)) { Inspecting = false; room.Restart(); return; }
            if (room.Active) return;
            VirtualBody body = trial.Body;
            if (Spend.Contains(mouse)) body.Spend(10);
            if (Drain.Contains(mouse)) body.Spend(body.Remaining);
            for (int i = 0; i < 3; i++)
                if (DamageButton(i).Contains(mouse)) body.Damage((Module)i, 15);
        }

        void BodyPanel()
        {
            Shade(.73f);
            RectFill(288, 68, 704, 574, Ink, .98f);
            RectFill(288, 68, 704, 5, Mint);
            VirtualBody b = trial.Body;
            Text(330, 95, 415, 54, "魂・仮想身体", 28);
            Button(new Rect(766, 106, 184, 38), "診断ヒント  " + (hints ? "ON" : "OFF"), false, 15);
            Text(330, 157, 620, 42, $"魂   {b.Remaining} / {b.Profile.Maximum}      {Benefits[(int)b.Profile.Ability]}", 21, b.Out ? Orange : Mint);
            Text(330, 203, 620, 34, $"歩行   {trial.Tune.Walk*b.SpeedFactor:F2} m/s       ジャンプ   {b.JumpHeight:F2} m       視野角   {b.ViewAngle:F0}°", 17);
            Text(330, 246, 630, 36, room.Match != null ? "市街地戦では試合終了後に魂と耐久が戻ります。" : b.Out ? "脱落しました。新しい走行で復帰できます。" :
                room.Active ? "消費・破損のテストは一人用で行えます。" : "一人用テスト    /    新しい走行を始めると魂と耐久値が戻ります。", 15, Muted);
            for (int i = 0; i < 3; i++)
            {
                Module part = (Module)i;
                int v = b.Integrity(part), max = b.Rules.Durability(part);
                float y = DamageButton(i).y;
                Text(330, y, 107, 40, PartsLabel[i], 17);
                RectFill(446, y + 16, 170, 8, Panel);
                RectFill(446, y + 16, 170f * v / max, 8, Mint);
                Text(645, y, 118, 40, v == 0 ? "消失" : $"{v} / {max}", 16, v == 0 ? Orange : Paper);
                if (!room.Active && !b.Out && v > 0) Button(DamageButton(i), "耐久  −15", false, 16);
            }
            if (!room.Active && !b.Out)
            {
                if (b.Remaining >= 10) Button(Spend, "魂を 10 消費", false, 16);
                Button(Drain, "残りの魂をすべて消費", false, 16);
            }
            Button(Return, "設定に戻る", false, 17);
            if (room.Match == null) Button(ResetRun, "新しい走行を始める", true, 17);
        }
    }
}
