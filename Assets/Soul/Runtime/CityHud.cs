using UnityEngine;

namespace Soul
{
    sealed partial class CourseHud
    {
        static readonly Rect PracticeButton = new(226, 546, 828, 40);
        static readonly Rect DoneButton = new(456, 548, 368, 58);
        static readonly Rect PracticeExit = new(290,548,380,58), Retry = new(688,548,302,58);
        static readonly string[] Roles = { "前衛","遊撃","狙撃" };
        static readonly string[] OrderKeys = { "G","F","T","B","H","K","L","P","N","M","J","Y","U","I","O","Z" };
        static readonly string[] Squads = { "A", "B", "C", "D" };
        static readonly int[] Colors = { Mint, 0xff9763, 0xb09cff, 0xffd771 };
        public static int Accent(Trial t) => t.Match == null ? Parts.Orange : Colors[t.Match.Team(t.Seat)];

        public void MatchChanged()
        {
            CancelBinding();
            voicePanel = LeagueOpen = false;
            rooms = Inspecting = Equipping = false;
        }

        public void ResultInput()
        {
            UpdateLayout();
            if (room.Solo && !room.Casual)
            {
                if (Retry.Contains(mouse)) room.RetryPractice();
                else if (PracticeExit.Contains(mouse)) room.ReturnToCourse();
                return;
            }
            if (!DoneButton.Contains(mouse)) return;
            if (room.HostingLeague) return;
            if (room.Host) room.ReturnToCourse();
            else room.Stop();
        }

        void ResultsPanel()
        {
            CityMatch match = room.Match;
            int side = match.Team(room.Self);
            Shade(.78f);
            RectFill(211, 76, 858, 568, Ink, .98f);
            RectFill(211, 76, 858, 5, Colors[side]);
            Text(256, 103, 480, 36, "TIDE SQUARE     /     RESULT", 15, Mint);
            Text(256, 139, 522, 63, $"チーム {Squads[side]}     {match.Rank(side)} 位", 36);
            Text(680, 135, 342, 48, match.Remaining == 0 ? "時間終了" : "生存チームによる決着", 18, Paper, TextAnchor.MiddleRight);
            Text(680, 181, 342, 26, "撃破 1 pt    /    生存 2 pt", 14, Muted, TextAnchor.MiddleRight);
            Text(276, 217, 150, 32, "順位", 15, Muted);
            Text(390, 217, 152, 32, "チーム", 15, Muted);
            Text(606, 217, 110, 32, "撃破", 15, Muted);
            Text(748, 217, 110, 32, "生存", 15, Muted);
            Text(881, 217, 120, 32, "合計", 15, Muted, TextAnchor.MiddleRight);
            float y = 253;
            for (int rank = 1; rank <= match.Teams; rank++)
                for (int i = 0; i < match.Teams; i++)
                {
                    if (match.Rank(i) != rank) continue;
                    RectFill(256, y, 766, 56, i == side ? 0x23475b : Panel);
                    RectFill(256, y, 5, 56, Colors[i]);
                    Text(276, y, 112, 56, $"{rank} 位", 19, Paper);
                    Text(390, y, 198, 56, Squads[i] + (i == side ? "     /    自分" : ""), 18, Colors[i]);
                    Text(606, y, 110, 56, $"{match.Kills[i]}", 20);
                    Text(748, y, 110, 56, $"{match.Survivors(i)} 人", 18);
                    Text(875, y, 126, 56, $"{match.Score(i)} pt", 22, Colors[i], TextAnchor.MiddleRight);
                    y += 63;
                }
            if (room.Ranked && room.CpuCount>0)
                Text(256,504,768,34,"CPU 戦   /   履歴のみ保存・RP とクラン順位の変動なし",15,Mint,TextAnchor.MiddleCenter);
            else if (room.Ranked && room.Card != null)
                Text(256,504,768,34,$"{room.Card.summary}    {room.Card.rp} RP    /    個人セット {room.Card.played} / 3 戦    /    まもなく待機室に戻ります",15,Mint,TextAnchor.MiddleCenter);
            else if (!room.Host) Text(256, 504, 768, 34, room.Dedicated ? "このまま待つと次の試合に参加します。" : "ホストが結果を閉じると全員でコースに戻ります。", 15, Muted, TextAnchor.MiddleCenter);
            if (room.HostingLeague)
            {
                Text(348,548,584,58,"募集者はルームを維持したまま自動で戻ります",18,Mint,TextAnchor.MiddleCenter);
                return;
            }
            if (room.Solo && !room.Casual)
            {
                Button(PracticeExit,"練習コースへ戻る",false,18);
                Button(Retry,"同じ配置で再挑戦",true,18);
                return;
            }
            Button(DoneButton, room.Host ? "練習コースへ戻る" : "ルームを退出する", true, 18);
        }

        internal string OrderKey
        {
            get
            {
                foreach (string key in OrderKeys)
                {
                    bool free = true;
                    for (int i=0;i<Controls.Labels.Length;i++) if (trial.Bindings[(Command)i]==key) free = false;
                    if (free) return key;
                }
                return "";
            }
        }

        void CityOverlay()
        {
            CityMatch match = trial.Match;
            if (trial.Body.Out && room.Watching < 0) Shade(1);
            int side = match.Team(trial.Seat);
            int seconds = (match.Remaining + 119)/120;
            RectFill(526, 26, 228, 58, Ink, .95f);
            RectFill(526, 26, 228, 3, seconds <= 30 ? Orange : Mint);
            Text(526, 28, 228, 54, $"{seconds/60:00}:{seconds%60:00}", 28,
                seconds <= 30 ? Orange : Paper, TextAnchor.MiddleCenter);
            RectFill(32, 30, 252, 92, Ink, .94f);
            RectFill(32, 30, 4, 92, Colors[side]);
            Text(51, 38, 221, 26, "TIDE SQUARE    /    " + (room.Ranked ? "RANKED" : room.Casual || room.Dedicated ? "CASUAL" : room.Solo ? "練習" : "CUSTOM"), 14, Colors[side]);
            Text(51, 66, 160, 43, $"チーム {Squads[side]}", 23);
            Text(166, 66, 99, 43, $"{match.Score(side)} pt", 22, Colors[side], TextAnchor.MiddleRight);
            float row = 129;
            for (int i = 0; i < RoomWire.Capacity; i++)
            {
                if (match.Team(i) != side) continue;
                Trial t = room.Player(i);
                bool active = t != null && !t.Body.Out;
                RectFill(32, row, 252, 32, Ink, .89f);
                string who = i == trial.Seat ? "自分" : t?.Cpu==true ? "CPU "+Roles[match.Role(i)] : "味方";
                Text(50, row, 140, 32, $"P{i+1:00}   {who}", 14, active ? Paper : Muted);
                Text(142, row, 123, 32, t == null ? "退出" : active ? $"{t.Body.Remaining} 魂" : "脱落",
                    14, active ? Mint : Orange, TextAnchor.MiddleRight);
                row += 35;
                if (!active || t == trial || trial.InScope) continue;
                var p = view.WorldToScreenPoint(Parts.Point(t.Player.Eye) + Vector3.up*.52f);
                float x = (p.x-left)/scale, y = (Screen.height-p.y-top)/scale;
                if (p.z <= .1f || y < 95 || y > 475 || x < 310 || x > 1070) continue;
                RectFill(x-40,y-14,80,28,Ink,.93f);
                Text(x-40,y-14,80,28,$"{Squads[side]}   P{i+1:00}",14,Mint,TextAnchor.MiddleCenter);
            }
            if (room.CpuCount>0 && !trial.InScope)
            {
                var leader = match.Leader(trial);
                bool allies = match.HasCpuAlly(trial);
                RectFill(32,275,252,allies ? 71 : 40,Ink,.92f);
                RectFill(32,275,4,allies ? 71 : 40,Colors[side]);
                Text(48,281,223,27,$"CPU  {room.CpuCount} 人   /   {room.Count} 人",14,Muted);
                string order = leader?.Order==1 ? "集合" : leader?.Order==2 ? "挟撃" : "自律";
                string key = leader==trial ? OrderKey : leader==null ? "" : $"P{leader.Seat+1:00}";
                if (allies) Text(48,309,223,30,$"味方 CPU    {order}     {key}",16,Mint);
            }
            if (room.VoiceStatus != "")
            {
                RectFill(300,414,680,36,Ink,.94f);
                Text(300,414,680,36,room.VoiceStatus,15,Orange,TextAnchor.MiddleCenter);
            }
            if (room.Reconnecting)
            {
                RectFill(440,110,400,45,Ink,.95f);
                Text(440,110,400,45,"試合に再接続しています…",18,Orange,TextAnchor.MiddleCenter);
            }
            if (!room.Solo)
            {
                RectFill(32,464,226,35,Ink,.93f);
                string mic = !room.HasTeammate ? "送信停止" : room.MicrophoneMode == RoomSession.Mic.Open ? "マイク ON" :
                    room.MicrophoneMode == RoomSession.Mic.Push ? "V を長押し" : "マイク OFF";
                Text(48,464,204,35,"チーム VC    /    " + mic,14,room.MicrophoneMode == RoomSession.Mic.Open ? Orange : Mint);
            }
            if (trial.Body.Out)
            {
                RectFill(392,504,496,86,Ink,.94f);
                string label = room.Watching < 0 ? "観戦できる味方がいません" : $"味方を観戦中    /    P{room.Watching+1:00}";
                Text(392,510,496,36,label,21,Mint,TextAnchor.MiddleCenter);
                Text(392,546,496,33,room.Watching < 0 ? "試合終了を待っています" :
                    "左クリック   次へ      右クリック   前へ      マウス   視点",15,Paper,TextAnchor.MiddleCenter);
            }
            else SoulOverlay();
            if (trial.InScope) { ScopeStatus(); return; }
            if (!trial.Body.Out)
            {
                V pos = trial.Player.Position;
                foreach (var b in District.Buildings)
                {
                    if (System.Math.Abs(pos.X-b.X) > b.Half || System.Math.Abs(pos.Z-b.Z) > 7) continue;
                    int floor = 1 + (int)(pos.Y / District.Storey);
                    string label = floor > b.Floors ? "屋上" : $"{floor} 階   /   {b.Floors} 階建て";
                    RectFill(32,row,252,33,Ink,.9f);
                    Text(50,row,210,33,label,15,Orange);
                    break;
                }
                RectFill(637,357,6,6,Ink);
                RectFill(638,358,4,4,Paper);
                RectFill(623,359,9,2,Paper);
                RectFill(648,359,9,2,Paper);
                RectFill(639,344,2,8,Paper);
                RectFill(639,368,2,8,Paper);
                AbilityOverlay();
            }
            float start = 640 - match.Teams*91;
            for (int i = 0; i < match.Teams; i++)
            {
                float x = start + i*182;
                RectFill(x,623,174,56,Ink,.93f);
                RectFill(x,623,4,56,Colors[i]);
                Text(x+15,623,40,56,Squads[i],21,Colors[i]);
                Text(x+47,623,122,56,$"{match.Survivors(i)} 人    {match.Score(i)} pt",16);
            }
            RectFill(1080,631,168,42,Ink,.91f);
            Text(1080,631,168,42,trial.Bindings.Label(Command.Menu) + "   /   設定",15,Paper,TextAnchor.MiddleCenter);
        }
    }
}
