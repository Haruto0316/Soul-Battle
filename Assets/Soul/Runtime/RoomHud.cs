using UnityEngine;

namespace Soul
{
    sealed partial class CourseHud
    {
        readonly RoomSession room;
        readonly Camera view;
        bool rooms, relay, rankMenu;
        static readonly Rect RankTab = new(728,118,232,47);
        static readonly Rect LocalAccount = new(320,202,310,57), Recruit = new(648,202,312,57);
        static readonly Rect PasteCode = new(624,411,101,57);

        internal void OpenRankMenu()
        {
            if (room.Active) return;
            rooms = rankMenu = true;
            entered = "";
            room.Stop();
        }

        void JoinCode()
        {
            if (rankMenu) room.JoinLeague(entered);
            else room.Open(false,relay,entered);
        }

        string entered = "";
        static readonly Rect LocalTab = new(320, 194, 312, 54);
        static readonly Rect RelayTab = new(648, 194, 312, 54);
        static readonly Rect Create = new(320, 305, 640, 54);
        static readonly Rect Join = new(740, 411, 220, 57);
        static readonly Rect StartCity = new(320,391,307,52), FillCity = new(640,391,320,52);
        static readonly Rect Back = new(320, 535, 200, 46);
        static readonly Rect Leave = new(666, 535, 294, 46);

        public void ConnectionChanged()
        {
            CancelBinding();
            LeagueOpen = false;
            Inspecting = false;
            Equipping = false;
            rooms = !room.Ready && trial.Paused && (room.Status != "" || rooms && rankMenu);
            entered = "";
        }

        public bool RoomInput(string key)
        {
            if (LeagueOpen && key != "Mouse1") { LeagueKey(key); return true; }
            if (voicePanel && key != "Mouse1")
            {
                if (key == "Escape") voicePanel = false;
                return true;
            }
            if (!rooms || key == "Mouse1") return false;
            if (key == "Escape") GoBack();
            else if (!room.Active)
            {
                if (key == "Back" && entered.Length > 0) entered = entered.Substring(0, entered.Length - 1);
                else if (key == "Enter") JoinCode();
                else if (entered.Length < 12)
                {
                    if (key.Length == 1 && key[0] >= 'A' && key[0] <= 'Z') entered += key;
                    else if (key.Length == 2 && key[0] == 'D') entered += key[1];
                }
            }
            return true;
        }

        void GoBack()
        {
            if (room.Active && !room.Ready) room.Stop();
            rooms = rankMenu = false;
        }

        void ClickRoom()
        {
            if (Back.Contains(mouse)) GoBack();
            else if (room.Active)
            {
                if (StartCity.Contains(mouse) && room.Ready && room.Host && room.Match == null) room.StartMatch();
                else if (FillCity.Contains(mouse) && room.Ready && room.Match==null && room.Count<12)
                {
                    if (room.Host) room.StartMatch(true);
                    else if (room.Dedicated && !room.Ranked) room.ToggleFill();
                }
                else if (Leave.Contains(mouse)) { room.Stop(); rooms = false; }
            }
            else if (RankTab.Contains(mouse))
            {
                rankMenu = !rankMenu;
                entered = "";
                room.Stop();
            }
            else if (Join.Contains(mouse)) JoinCode();
            else if (PasteCode.Contains(mouse))
            {
                string pasted = GUIUtility.systemCopyBuffer.Trim().ToUpperInvariant();
                if (RoomWire.ValidCode(pasted)) entered = pasted;
                else room.Stop("参加コードは半角英数字で 4 ～ 12 文字です");
            }
            else if (rankMenu)
            {
                if (LocalAccount.Contains(mouse)) room.HostLeague(false);
                else if (Recruit.Contains(mouse)) room.HostLeague(true);
            }
            else if (LocalTab.Contains(mouse) || RelayTab.Contains(mouse))
            {
                relay = RelayTab.Contains(mouse);
                entered = "";
                room.Stop();
            }
            else if (Create.Contains(mouse)) room.Open(true, relay);
        }

        void RoomPanel()
        {
            RectFill(-left / scale, -top / scale, Screen.width / scale, Screen.height / scale, 0x061120, .74f);
            RectFill(278, 94, 724, 524, Ink, .98f);
            RectFill(278, 94, 724, 5, Mint);
            Text(320,118,400,51,rankMenu ? "ランク戦・アカウント" : "マルチプレイ",29);
            if (!room.Active)
            {
                Button(RankTab,rankMenu ? "カスタム戦へ" : "ランク戦・アカウント",false,16);
                if (rankMenu)
                {
                    Button(LocalAccount,"アカウント作成・確認",false,18);
                    Button(Recruit,"オンラインで募集",true,19);
                    Text(320,268,656,32,"この PC の鍵で初回登録します。名前・戦績・所属は募集元ごとに保存されます。",15,Muted);
                    Text(320,303,656,32,"1 人なら左上から登録し、個人戦またはクラン戦に参加後、CPU 補充を選べます。",15,Muted);
                    Text(320,335,656,29,"募集者が退出するとルームは終了します。",15,Orange);
                }
                else
                {
                    Button(LocalTab, "ローカル  /  同じ PC", !relay, 18);
                    Button(RelayTab, "Relay  /  インターネット", relay, 18);
                    Text(320, 251, 640, 44, relay ? "Unity の匿名認証と Relay を使って接続します。" :
                        "同じ PC でゲームをもう一つ起動して参加できます。", 16, Muted);
                    Button(Create, "ルームを作成", false, 19);
                }
                Text(320,367,610,38,rankMenu ? "オンラインのランク戦に参加   /   Relay 参加コード" : "参加コードをキーボードで入力   /   半角英数字",15,Mint);
                RectFill(320,411,295,57,Panel);
                Text(338,410,270,57,entered + "_",23);
                Button(PasteCode,"貼付",false,16);
                Button(Join, "参加する", true, 18);
                Text(320, 474, 640, 47, room.Status, 16, Orange);
            }
            else
            {
                string side = room.Dedicated ? "DEDICATED" : room.Host ? "HOST" : "GUEST";
                Text(320, 190, 640, 42, (room.Relay ? "RELAY" : "LOCAL") + "    /    " + side, 19, Mint);
                Text(320, 242, 640, 82, room.Ready ? room.Code : room.Status, room.Ready ? 40 : 24);
                if (room.Ready)
                {
                    Text(320, 330, 630, 46, $"参加中   {room.Count} / {RoomWire.Capacity} 人     自分   P{room.Self+1:00}", 21);
                    if (room.Match==null && (room.Host || room.Dedicated && !room.Ranked))
                    {
                        if (room.Host && room.Count>=2) Button(StartCity,"現在の人数で開始",room.Count==12,17);
                        else Text(320,391,309,52,room.Host ? "1 人でも CPU と戦えます" :
                            $"補充に同意  {room.FillVotes} / {room.Count} 人",16,Muted);
                        if (room.Count<12) Button(FillCity,trial.Fill ? "CPU 補充を取り消す" :
                            $"CPU {12-room.Count} 人を補充して開始",!trial.Fill,17);
                    }
                    else
                    {
                        string hint;
                        if (room.Dedicated) hint = room.Match == null ?
                            "専用サーバー    /    12 人揃うと自動で開始します。" : "専用サーバーで試合中です。";
                        else if (room.Match != null) hint = "試合中です。ホストが退出するとルームは解散します。";
                        else hint = room.Host ? "参加コードを共有してください。2 人以上で市街地戦を開始できます。" :
                            "市街地戦はホストが開始できます。";
                        Text(320,399,630,50,hint,16,Muted);
                    }
                    Text(320, 459, 630, 40, $"送信   {room.SentBytes / 1024} KiB      受信   {room.ReceivedBytes / 1024} KiB      更新平均   {room.MeanUpdateMs:F2} ms", 15, Mint);
                }
                Button(Leave, room.Ready ? (room.Host ? "解散して退出" : "退出") : "キャンセル", true, 16);
            }
            Button(Back, "設定に戻る", false, 16);
        }

        void RoomOverlay()
        {
            if (!room.Ready)
            {
                RectFill(32, 143, 256, 32, Ink, .88f);
                Text(48, 143, 232, 32, trial.Bindings.Label(Command.Menu) + "   /   市街地戦・マルチ・設定", 14, Mint);
                return;
            }
            RectFill(409, 30, 462, 51, Ink, .92f);
            if (room.CourseRace)
            {
                int ahead = 0;
                for (int i=1;i<room.Count;i++)
                {
                    Trial cpu = room.Player(i);
                    if (trial.Complete ? cpu.Complete && cpu.Time<trial.Time :
                        cpu.Complete || cpu.Player.Position.Z>trial.Player.Position.Z) ahead++;
                }
                Text(421,30,438,51,$"CPU レース     /     {ahead+1} 位    /    12 人",19,Mint,TextAnchor.MiddleCenter);
                return;
            }
            string kind = room.Relay ? "RELAY" : "LOCAL";
            Text(421, 30, 438, 51, $"{kind}    {room.Code}     /     P{room.Self+1:00}     /     {room.Count} 人",
                19, Mint, TextAnchor.MiddleCenter);
            RectFill(409, 83, 462, 32, Ink, .9f);
            string hint = room.Ranked ? trial.Bindings.Label(Command.Menu) + " → ランク戦・アカウント" : room.Dedicated ? "専用サーバー    /    12 人で自動開始" : room.Host ? room.Count < 2 ? "設定 → ルーム情報・退出 → CPU を補充して開始" :
                trial.Bindings.Label(Command.Menu) + " → ルーム情報・退出 → 市街地戦を開始" : "ホストが市街地戦を開始できます";
            Text(409, 83, 462, 32, hint, 14, Paper, TextAnchor.MiddleCenter);
            for (int i = 0; i < RoomWire.Capacity; i++)
            {
                Trial other = room.Player(i);
                if (other == null || other == trial || other.Body.Out) continue;
                Vector3 p = view.WorldToScreenPoint(Parts.Point(other.Player.Eye) + Vector3.up * .48f);
                if (p.z < .1f) continue;
                float x = (p.x - left) / scale, y = (Screen.height - p.y - top) / scale;
                if (y < 98 || y > 593 || x < 40 || x > 1240) continue;
                RectFill(x - 34, y - 13, 68, 26, Ink, .87f);
                Text(x - 34, y - 13, 68, 26, $"P{i+1:00}", 15, Mint, TextAnchor.MiddleCenter);
            }
        }
    }
}
