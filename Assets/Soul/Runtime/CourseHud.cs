using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Soul
{
    // Draw in a 1280 x 720 safe area. Hit testing uses the same transform as rendering.
    sealed partial class CourseHud
    {
        const int Ink = 0x101e34, Panel = 0x1c3048, Paper = 0xf6fbff, Muted = 0xa7bdd0;
        const int Mint = 0x66f7df, Orange = 0xff793e;
        static readonly string[] Missions = { "バーを跳び越える", "低い通路をくぐる", "ゲートを駆け抜ける", "走行完了" };
        static readonly string[] Steps = { "JUMP", "CROUCH", "DASH", "FINISH" };
        static readonly Command[] Actions = { Command.Jump, Command.Crouch, Command.Dash, Command.Menu };
        readonly Trial trial;
        readonly Font font;
        GUIStyle style;
        // Input must work on the first paused frame, even before OnGUI repaints.
        readonly List<(Rect Area, Func<string> Label, Action Press)> buttons = new();
        int editing = -1;
        float scale, left, top;
        Vector2 mouse;
        public bool Waiting => editing >= 0;

        public CourseHud(Trial game, RoomSession connection, Camera camera)
        {
            room = connection;
            view = camera;
            trial = game;
            Title = trial.Profile.Code == 0;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "Arial" }, 30);
            for (int i = 0; i < Controls.Labels.Length; i++)
            {
                int index = i;
                buttons.Add((BindingArea(i),
                    () => editing == index ? "入力待ち" : trial.Bindings.Label((Command)index),
                    () => editing = index));
            }
            buttons.Add((BindingArea(15), () => trial.Bindings.ToggleZoom ? "切替" : "長押し",
                () => trial.Bindings.ToggleZoom = !trial.Bindings.ToggleZoom));
            buttons.Add((new Rect(354, 499, 40, 36), () => "−",
                () => trial.Bindings.Sensitivity = Mathf.Max(1, trial.Bindings.Sensitivity - 1)));
            buttons.Add((new Rect(457, 499, 40, 36), () => "+",
                () => trial.Bindings.Sensitivity = Mathf.Min(30, trial.Bindings.Sensitivity + 1)));
            buttons.Add((new Rect(529, 499, 245, 36),
                () => "ダッシュ   /   " + (trial.Bindings.ToggleDash ? "切替" : "長押し"),
                () => trial.Bindings.ToggleDash = !trial.Bindings.ToggleDash));
            buttons.Add((new Rect(786, 499, 268, 36),
                () => "しゃがみ   /   " + (trial.Bindings.ToggleCrouch ? "切替" : "長押し"),
                () => trial.Bindings.ToggleCrouch = !trial.Bindings.ToggleCrouch));
            buttons.Add((new Rect(226, 598, 149, 49), () => "終了", Quit));
            buttons.Add((new Rect(389, 598, 195, 49), () => "初期設定に戻す", () => trial.Bindings = new Controls()));
            buttons.Add((new Rect(598, 598, 212, 49), () => room.Match == null ? "最初から走る" : "装備を確認",
                () => { if (room.Match == null) room.Restart(); else OpenEquipment(); }));
            buttons.Add((new Rect(392, 64, 187, 42), () => "能力装備", OpenEquipment));
            buttons.Add((new Rect(595, 64, 199, 42), () => "魂・仮想身体", () => Inspecting = true));
            buttons.Add((new Rect(810, 64, 244, 42), () => room.Ranked && room.Match == null ? "ランク戦・アカウント" : room.Solo ? "プレイを終了" : room.Ready ? "ルーム情報・退出" : "マルチプレイ",
                () => { if (room.Ranked && room.Match == null) OpenLeague();
                    else if (room.Solo) room.Stop(); else rooms = true; }));
            buttons.Add((new Rect(824, 598, 230, 49), () => "再開", () => trial.Pause(false)));
        }

        static Rect BindingArea(int i) => new Rect(i < 8 ? 422 : 855, 181 + 37 * (i % 8), 199, 30);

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

        void UpdateLayout()
        {
            scale = Mathf.Max(.01f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
            left = (Screen.width - scale * 1280) / 2;
            top = (Screen.height - scale * 720) / 2;
            Vector2 pos = Mouse.current == null ? Vector2.zero : Mouse.current.position.ReadValue();
            mouse = new Vector2((pos.x - left) / scale, (Screen.height - pos.y - top) / scale);
        }

        public void Click()
        {
            if (Waiting || !trial.Paused) return;
            UpdateLayout();
            if (LeagueOpen) { ClickLeague(); return; }
            if (voicePanel) { ClickVoice(); return; }
            if (rooms) { ClickRoom(); return; }
            if (trial.Match != null && !room.Solo && PracticeButton.Contains(mouse)) { OpenVoice(); return; }
            if (!room.Active)
            {
                if (HomeButton.Contains(mouse)) { Home = true; return; }
                if (LookButton.Contains(mouse)) { OpenLook(); return; }
                if (GuideButton.Contains(mouse)) { StartGuide(); return; }
                if (PracticeButton.Contains(mouse)) { room.PracticeCity(); return; }
            }
            foreach (var button in buttons)
            {
                if (!button.Area.Contains(mouse)) continue;
                button.Press();
                return;
            }
        }

        static Color Tint(int rgb, float alpha = 1) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);

        static void RectFill(float x, float y, float w, float h, int color, float alpha = 1)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (previewSurface != null)
            {
                previewSurface.SetPass(0);
                GL.Begin(GL.QUADS);
                GL.Color(Tint(color, alpha));
                GL.Vertex3(x,y,0); GL.Vertex3(x+w,y,0);
                GL.Vertex3(x+w,y+h,0); GL.Vertex3(x,y+h,0);
                GL.End();
                return;
            }
#endif
            GUI.color = Tint(color, alpha);
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Text(float x, float y, float width, float height, string text, int size,
            int color = Paper, TextAnchor align = TextAnchor.MiddleLeft, bool bold = true)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (previewSurface != null)
            {
                PreviewText(x, y, width, height, text, size, color, align, bold);
                return;
            }
#endif
            style.fontSize = size;
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            style.normal.textColor = Tint(color);
            style.alignment = align;
            GUI.Label(new Rect(x, y, width, height), text, style);
        }

        void Button(Rect area, string text, bool accent, int size)
        {
            bool hover = !Waiting && area.Contains(mouse);
            RectFill(area.x, area.y, area.width, area.height, hover ? Mint : accent ? Orange : Panel);
            Text(area.x, area.y, area.width, area.height, text, size, hover || accent ? Ink : Paper,
                TextAnchor.MiddleCenter);
        }

        public void Draw()
        {
            if (style == null) style = new GUIStyle { font = font, clipping = TextClipping.Clip };
            UpdateLayout();
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(left, top, 0), Quaternion.identity, Vector3.one * scale);
            DrawPanels();
            GUI.matrix = previous;
        }

        void DrawPanels()
        {
            if (Title || Home || Dressing) LobbyPanel();
            else if (trial.Profile.Code == 0) Questionnaire();
            else if (Lesson >= 0)
            {
                if (Lesson < 9) { Status(); SoulOverlay(); AbilityOverlay(); }
                GuidePanel();
            }
            else if (room.Match?.Finished == true) ResultsPanel();
            else if (Equipping) EquipmentPanel();
            else if (Inspecting) BodyPanel();
            else if (trial.Paused && LeagueOpen) LeaguePanel();
            else if (trial.Paused && voicePanel) VoicePanel();
            else if (trial.Paused && rooms) RoomPanel();
            else if (trial.Paused) Menu();
            else if (trial.Match != null) CityOverlay();
            else if (trial.InScope) { SoulOverlay(); ScopeStatus(); }
            else { Status(); RoomOverlay(); SoulOverlay(); AbilityOverlay(); }
            DrawImpact();
        }

        void ScopeStatus()
        {
            var run = trial.Powers;
            var slot = run.Selected(0);
            var controls = trial.Bindings;
            RectFill(1022, 518, 226, 88, Ink, .93f);
            Text(1038, 521, 194, 32, slot.Def.Name, 16, Mint);
            Text(1038, 552, 112, 42, $"{slot.Amount} / {slot.Def.Capacity}", 22);
            for (int i = 0; i < 3; i++)
                RectFill(1158 + i*24, 565, 17, 14, i*slot.Def.Capacity < slot.Amount*3 ? Mint : 0x40536a);
            string status = slot.Wait > 0 ? SlotStatus(run.Hands[0].Selected, true)
                : $"{controls.Label(Command.Reload)}   リロード";
            Text(1022, 613, 226, 29, status, 15, Paper, TextAnchor.MiddleRight);
            Text(1022, 644, 226, 29, controls.ToggleZoom ? $"{controls.Label(Command.UseRight)}で解除" :
                $"{controls.Label(Command.UseRight)}を離して解除", 15, Muted, TextAnchor.MiddleRight);
            if (run.NoticeTime > 0)
            {
                RectFill(451, 573, 378, 32, Ink, .88f);
                Text(451, 573, 378, 32, Notices[run.Notice], 15, Paper, TextAnchor.MiddleCenter);
            }
        }

        void Status()
        {
            var c = trial.Bindings;
            Motor m = trial.Player;
            int stage = trial.Stage;
            if (Lesson < 0)
            {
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
            }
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

            if (Lesson >= 0) return;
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
            if (!room.Active && !Waiting) Button(HomeButton,"ホーム",false,17);
            else Text(225, 64, 167, 46, "操作設定", 27);
            Text(226, 109, 829, 30, Waiting ? "割り当てるキーまたはマウスボタンを押してください" :
                "ボタンを選んでキーを入力すると自動保存します。重複時は割り当てを交換します。", 15, Muted);
            Text(226, 147, 361, 27, "基本操作", 16, Mint);
            Text(659, 147, 400, 27, room.Ready ? "能力操作   /   ルーム進行中" : "能力操作", 16, Mint);
            for (int i = 0; i < buttons.Count; i++)
            {
                var button = buttons[i];
                bool binding = i < Controls.Labels.Length;
                if (binding)
                    Text(button.Area.x - 196, button.Area.y, 182, 31, Controls.Labels[i], 16, i < 8 ? Paper : Muted);
                Button(button.Area, button.Label(), i == editing || i == buttons.Count - 1, binding ? 15 : 16);
            }
            Text(659, 440, 182, 31, "スコープズーム", 16, Muted);
            RectFill(226, 485, 828, 1, 0x354861);
            Text(226, 499, 145, 36, "マウス感度", 16);
            Text(396, 499, 60, 36, (c.Sensitivity * .1f).ToString("0.0"), 17, Paper, TextAnchor.MiddleCenter);
            if (!room.Active && !Waiting)
            {
                Button(new Rect(226,546,376,40),"市街地で練習    /    2 対 2・NPC 3 人",false,16);
                Button(LookButton,"外見変更",false,16);
                Button(GuideButton,"チュートリアル",false,16);
            }
            else if (trial.Match != null && !room.Solo && !Waiting) Button(PracticeButton,"チーム音声    /    マイク・音量・ブロック・通報",false,16);
            else Text(226, 548, 818, 33, Waiting ? (editing == (int)Command.Menu ?
                "現在のキーを押すと変更せずに戻ります。" : "Esc で割り当てをキャンセル") :
                room.CourseRace ? "CPU レースを一時停止しました。最初から走ると全員が戻ります。" : room.Ranked && room.Match == null ? "ランク戦・アカウントからマッチングに参加できます。" : room.Match == null ? "ルーム情報からホストが市街地戦を開始できます。" : room.Solo ? "練習を一時停止しました。" : "設定中も試合は進行します。", 14, Muted);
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
