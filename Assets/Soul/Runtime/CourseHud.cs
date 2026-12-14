using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Soul
{
    // Draw in a 1280 x 720 safe area. Hit testing uses the same transform as rendering.
    sealed class CourseHud
    {
        const int Ink = 0x101e34, Panel = 0x1c3048, Paper = 0xf6fbff, Muted = 0xa7bdd0;
        const int Mint = 0x66f7df, Orange = 0xff793e;
        static readonly string[] Missions = { "バーを跳び越える", "低い通路をくぐる", "ゲートを駆け抜ける", "走行完了" };
        static readonly string[] Steps = { "JUMP", "CROUCH", "DASH", "FINISH" };
        static readonly Command[] Actions = { Command.Jump, Command.Crouch, Command.Dash, Command.Menu };
        readonly Trial trial;
        readonly Font font;
        GUIStyle style;
        Action<Vector2> click;
        int editing = -1;
        float scale, left, top;
        Vector2 mouse;
        public bool Waiting => editing >= 0;

        public CourseHud(Trial game)
        {
            trial = game;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "Arial" }, 30);
        }

        public void Dispose()
        {
            if (font != null) UnityEngine.Object.Destroy(font);
        }

        public void CancelBinding() => editing = -1;

        public void Rebind(string key)
        {
            if (key != "Escape" || editing == (int)Command.Menu)
                trial.Bindings.Bind((Command)editing, key);
            CancelBinding();
        }

        Vector2 Pointer()
        {
            Vector2 pos = Mouse.current == null ? Vector2.zero : Mouse.current.position.ReadValue();
            return new Vector2((pos.x - left) / scale, (Screen.height - pos.y - top) / scale);
        }

        public void Click()
        {
            if (click != null) click(Pointer());
        }

        static Color Tint(int rgb, float alpha = 1) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);

        static void RectFill(float x, float y, float w, float h, int color, float alpha = 1)
        {
            GUI.color = Tint(color, alpha);
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Text(float x, float y, float width, float height, string text, int size,
            int color = Paper, TextAnchor align = TextAnchor.MiddleLeft, bool bold = true)
        {
            style.fontSize = size;
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            style.normal.textColor = Tint(color);
            style.alignment = align;
            GUI.Label(new Rect(x, y, width, height), text, style);
        }

        void Button(float x, float y, float width, float height, string text, Action action,
            bool accent = false, int size = 16)
        {
            var rect = new Rect(x, y, width, height);
            bool hover = !Waiting && rect.Contains(mouse);
            RectFill(x, y, width, height, hover ? Mint : accent ? Orange : Panel);
            Text(x, y, width, height, text, size, hover || accent ? Ink : Paper, TextAnchor.MiddleCenter);
            if (!Waiting)
                click += pos => { if (rect.Contains(pos)) action(); };
        }

        public void Draw()
        {
            if (style == null) style = new GUIStyle { font = font, clipping = TextClipping.Clip };
            scale = Mathf.Max(.01f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
            left = (Screen.width - scale * 1280) / 2;
            top = (Screen.height - scale * 720) / 2;
            mouse = Pointer();
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(left, top, 0), Quaternion.identity, Vector3.one * scale);
            click = null;
            if (trial.Paused) Menu();
            else Status();
            GUI.matrix = previous;
        }

        void Status()
        {
            var c = trial.Bindings;
            Motor m = trial.Player;
            int stage = trial.Stage;
            RectFill(32, 30, 332, 108, Ink, .91f);
            RectFill(32, 30, 5, 108, trial.Complete ? Mint : Orange);
            Text(54, 39, 232, 23, "BAY  07     /     MOVEMENT", 13, Mint);
            Text(263, 39, 80, 23, "0" + stage + "   /   03", 13, Paper, TextAnchor.MiddleRight);
            Text(53, 63, 293, 39, Missions[stage], 23);
            for (int i = 0; i < 3; i++)
                RectFill(55 + i * 98, 116, 90, 4, i < stage ? Mint : i == stage ? Orange : 0x40536a);

            RectFill(1024, 30, 224, 65, Ink, .9f);
            Text(1043, 31, 65, 63, "TIME", 13, Muted);
            var time = TimeSpan.FromSeconds(trial.Time);
            Text(1094, 28, 134, 66, time.ToString(@"mm\:ss\.ff"), 27, trial.Complete ? Mint : Paper,
                TextAnchor.MiddleRight);
            RectFill(637, 357, 6, 6, Ink, .62f);
            RectFill(638, 358, 4, 4, Paper);
            foreach (int s in new[] { -1, 1 })
            {
                RectFill(637 + s * 11, 359, 6, 2, Paper);
                RectFill(639, 357 + s * 11, 2, 6, Paper);
            }

            RectFill(32, 613, 226, 75, Ink, .91f);
            Text(51, 618, 97, 39, m.Low ? "LOW" : !m.Grounded ? "AIR" : m.Speed < .1 ? "IDLE" :
                m.Running ? "DASH" : "WALK", 18, Mint);
            Text(133, 618, 105, 39, m.Speed.ToString("0.0") + "  m/s", 16, Paper, TextAnchor.MiddleRight);
            for (int i = 0; i < 16; i++)
                RectFill(52 + i * 11.8f, 662, 9, 8, i < m.Speed / trial.Tune.Dash * 16 - .01 ? Mint : 0x42546c);

            RectFill(457, 624, 366, 64, Ink, .91f);
            RectFill(471, 637, 104, 38, trial.Complete ? Mint : Orange);
            Text(471, 637, 104, 38, c.Label(Actions[stage]), 15, Ink, TextAnchor.MiddleCenter);
            Text(591, 631, 222, 24, Steps[stage], 13, Mint);
            Text(591, 652, 220, 27, trial.Complete ? "メニューから再挑戦" :
                stage == 0 ? "バーの手前でジャンプ" :
                stage == 1 ? (c.ToggleCrouch ? "押してしゃがむ" : "押しながら通過") :
                c.ToggleDash ? "押してダッシュ" : "押しながら走る", 15);
            RectFill(1012, 613, 236, 75, Ink, .91f);
            string keys = c.Label(Command.Forward) + " " + c.Label(Command.Left) + " " +
                c.Label(Command.Back) + " " + c.Label(Command.Right);
            Text(1027, 620, 206, 27, keys + "    移動", keys.Length > 15 ? 11 : 15, Paper);
            Text(1027, 650, 212, 25, "視点  マウス    /    設定  " + c.Label(Command.Menu), 13, Muted);
        }

        void Menu()
        {
            Controls c = trial.Bindings;
            RectFill(-left / scale, -top / scale, Screen.width / scale, Screen.height / scale, 0x061120, .73f);
            RectFill(185, 40, 910, 640, Ink, .97f);
            RectFill(185, 40, 910, 4, Mint);
            Text(225, 64, 370, 46, "操作設定", 30);
            Text(779, 65, 275, 45, "BAY  07     /     PAUSED", 15, Mint, TextAnchor.MiddleRight);
            Text(226, 109, 829, 30, Waiting ? "割り当てるキーまたはマウスボタンを押してください" :
                "ボタンを選んでキーを入力すると自動保存します。重複時は割り当てを交換します。", 15, Muted);
            Text(226, 147, 361, 27, "基本操作", 16, Mint);
            Text(659, 147, 400, 27, "能力操作  /  Phase 4 で使用予定", 16, Muted);
            for (int i = 0; i < Controls.Labels.Length; i++)
            {
                int index = i;
                float x = i < 8 ? 226 : 659, y = 181 + 37 * (i % 8);
                Text(x, y, 182, 31, Controls.Labels[i], 16, i < 8 ? Paper : Muted);
                Button(x + 196, y, 199, 30, editing == i ? "入力待ち" : c.Label((Command)i),
                    () => editing = index, editing == i, 15);
            }
            RectFill(226, 485, 828, 1, 0x354861);
            Text(226, 499, 145, 36, "マウス感度", 16);
            Button(354, 499, 40, 36, "−", () => c.Sensitivity = Mathf.Max(1, c.Sensitivity - 1));
            Text(396, 499, 60, 36, (c.Sensitivity * .1f).ToString("0.0"), 17, Paper, TextAnchor.MiddleCenter);
            Button(457, 499, 40, 36, "+", () => c.Sensitivity = Mathf.Min(30, c.Sensitivity + 1));
            Button(529, 499, 245, 36, "ダッシュ   /   " + (c.ToggleDash ? "切替" : "長押し"),
                () => c.ToggleDash = !c.ToggleDash);
            Button(786, 499, 268, 36, "しゃがみ   /   " + (c.ToggleCrouch ? "切替" : "長押し"),
                () => c.ToggleCrouch = !c.ToggleCrouch);
            Text(226, 548, 818, 33, Waiting ? (editing == (int)Command.Menu ?
                "現在のキーを押すと変更せずに戻ります。" : "Esc で割り当てをキャンセル") :
                "移動とマウス視点でコースを進み、ジャンプ・しゃがみ・ダッシュを順番に試せます。", 14, Muted);
            Button(226, 598, 149, 49, "終了", Quit);
            Button(389, 598, 195, 49, "初期設定に戻す", () => trial.Bindings = new Controls());
            Button(598, 598, 212, 49, "最初から走る", trial.Reset);
            Button(824, 598, 230, 49, "再開", () => trial.Pause(false), true);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
