using UnityEngine;

namespace Soul
{
    sealed partial class CourseHud
    {
        internal bool LeagueOpen;
        string leagueInput = "";
        LeagueOp tab = LeagueOp.Home;
        string confirm = "";
        static readonly string[] TabNames = { "プロフィール", "試合履歴", "個人順位", "クラン順位", "所属メンバー" };
        static Rect LeagueTab(int i) => new(133+i*145,180,138,41);
        static Rect LeagueButton(int i) => new(894,183+i*53,251,44);
        static readonly Rect LeaveLeague = new(951,580,194,44), LeagueBack = new(751,580,184,44);
        static readonly Rect Previous = new(681,246,74,34), NextPage = new(765,246,79,34);
        static readonly Rect Paste = new(406,498,75,43), Rename = new(493,498,112,43);
        static readonly Rect CreateClan = new(615,498,113,43), InviteClan = new(738,498,113,43);
        static readonly Rect HostOnline = new(894,461,251,47);
        static readonly Rect ShareCode = new(467,84,147,40);
        static readonly Rect Access = new(384,412,512,56);

        internal void OpenLeague()
        {
            if (!room.Ranked || room.Match != null) return;
            LeagueOpen = true;
            rooms = false;
            leagueInput = confirm = "";
            tab = LeagueOp.Home;
            if (room.Card != null) room.Request(tab);
        }

        void LeagueKey(string key)
        {
            if (key == "Escape") { LeagueOpen = false; return; }
            if (key == "Back" && leagueInput.Length > 0) leagueInput = leagueInput.Substring(0,leagueInput.Length-1);
            if (leagueInput.Length >= 12) return;
            if (key.Length == 1 && key[0] >= 'A' && key[0] <= 'Z') leagueInput += key;
            if (key.Length == 2 && key[0] == 'D') leagueInput += key[1];
        }

        void ClickLeague()
        {
            if (LeaveLeague.Contains(mouse))
            {
                if (room.HostingLeague && room.Count > 1 && confirm != "close") { confirm = "close"; return; }
                LeagueOpen = false;
                room.Stop();
                OpenRankMenu();
                return;
            }
            if (ShareCode.Contains(mouse) && room.Relay)
            {
                GUIUtility.systemCopyBuffer = room.Code;
                confirm = "copied";
                return;
            }
            if (LeagueBack.Contains(mouse)) { LeagueOpen = false; return; }
            var card = room.Card;
            if (card == null)
            {
                if (Access.Contains(mouse)) room.Request(LeagueOp.Login);
                return;
            }
            string prior = confirm;
            confirm = "";
            for (int i = 0; i < TabNames.Length; i++)
                if (LeagueTab(i).Contains(mouse))
                {
                    tab = (LeagueOp)((int)LeagueOp.Home+i);
                    room.Request(tab);
                    return;
                }
            if (Previous.Contains(mouse) && card.page > 0) room.Request(tab,(card.page-1).ToString());
            else if (NextPage.Contains(mouse) && card.more) room.Request(tab,(card.page+1).ToString());
            else if (card.queue != 0)
            {
                if (LeagueButton(0).Contains(mouse)) room.Request(LeagueOp.Cancel);
                else if (LeagueButton(2).Contains(mouse) && room.Count<12) room.ToggleFill();
            }
            else if (room.HostingLeague && !room.Relay && HostOnline.Contains(mouse))
            {
                room.Stop();
                LeagueOpen = false;
                OpenRankMenu();
                room.HostLeague(true);
            }
            else if (LeagueButton(0).Contains(mouse)) room.Request(LeagueOp.Personal);
            else if (LeagueButton(1).Contains(mouse)) room.Request(LeagueOp.Squad);
            else if (LeagueButton(2).Contains(mouse)) room.Request(LeagueOp.Backup);
            else if (LeagueButton(3).Contains(mouse))
            {
                if (prior != "restore") { confirm = "restore"; return; }
                if (!Loadout.Valid(card.layout) || !Costume.Valid(card.outfit)) return;
                LeagueOpen = false;
                room.Stop();
                trial.Equip(card.layout);
                trial.Outfit = card.outfit;
                trial.TutorialDone |= card.tutorialDone;
                SaveLook();
                trial.Bindings = Controls.Parse(card.controls);
                PlayerPrefs.SetInt(EquipmentKey,card.layout);
            }
            else if (LeagueButton(4).Contains(mouse))
            {
                if (card.clan != 0)
                {
                    if (prior != "leave") { confirm = "leave"; return; }
                    room.Request(LeagueOp.LeaveClan);
                }
                else if (card.invitation != 0) room.Request(LeagueOp.Join);
            }
            else if (Paste.Contains(mouse))
            {
                string input = GUIUtility.systemCopyBuffer.Trim();
                if (input.Length <= 12) leagueInput = input;
            }
            else if (Rename.Contains(mouse)) room.Request(LeagueOp.Rename,leagueInput);
            else if (CreateClan.Contains(mouse) && card.clan == 0) room.Request(LeagueOp.Create,leagueInput);
            else if (InviteClan.Contains(mouse) && card.leader) room.Request(LeagueOp.Invite,leagueInput);
        }

        void LeaguePanel()
        {
            Shade(.83f);
            RectFill(96,66,1088,591,Ink,.98f);
            RectFill(96,66,1088,5,Mint);
            Text(133,87,330,34,room.Relay ? "参加コード    " + room.Code : "この PC    /    アカウント",19,Mint);
            if (room.Relay) Button(ShareCode,confirm == "copied" ? "コピー済み" : "コードをコピー",false,14);
            Text(133,118,530,45,room.Card == null ? "ランク戦に参加" : $"{room.Card.name}    #{room.Card.id}",27);
            var a = room.Card;
            if (a == null)
            {
                Text(160,216,960,52,"この PC のアカウント鍵でログイン",25,Paper,TextAnchor.MiddleCenter);
                Text(160,280,960,38,"初回は鍵を作成し、現在の装備・外見と操作設定をこのサーバーに保存します。",17,Muted,TextAnchor.MiddleCenter);
                Text(160,320,960,38,"別の PC では同じ鍵が必要です。鍵は他の人に渡さないでください。",17,Muted,TextAnchor.MiddleCenter);
                Button(Access,"鍵を使ってログイン   /   初回登録",true,19);
            }
            else
            {
                Text(626,87,519,38,$"{a.summary}    /    {a.rp} RP",25,Mint,TextAnchor.MiddleRight);
                Text(626,127,519,32,$"個人セット  {a.played} / 3     2 位以内  {a.top} 回     準備完了  {a.waiting} / 12",15,Muted,TextAnchor.MiddleRight);
                for (int i = 0; i < TabNames.Length; i++) Button(LeagueTab(i),TabNames[i],tab == (LeagueOp)((int)LeagueOp.Home+i),15);
                RectFill(133,232,718,253,0x14263c);
                Text(154,244,521,38,a.title,17,Mint);
                if (a.page > 0) Button(Previous,"前へ",false,14);
                if (a.more) Button(NextPage,"次へ",false,14);
                if (a.lines.Length == 0) Text(154,324,632,42,"まだ表示できる記録がありません",17,Muted);
                for (int i = 0; i < a.lines.Length; i++)
                {
                    if (i%2 == 0) RectFill(146,290+i*37,692,35,Panel);
                    Text(157,290+i*37,672,35,a.lines[i],16);
                }
                if (a.queue == 0)
                {
                    if (room.HostingLeague && !room.Relay) Button(HostOnline,"オンラインで募集",false,16);
                    Button(LeagueButton(0),"個人ランク戦に参加",true,16);
                    Button(LeagueButton(1),"クラン戦に参加",false,16);
                    Button(LeagueButton(2),"装備・外見・設定を保存",false,15);
                    Button(LeagueButton(3),confirm == "restore" ? "もう一度押して復元・退出" : "装備・外見・設定を復元して退出",confirm == "restore",15);
                    if (a.clan != 0 || a.invitation != 0)
                        Button(LeagueButton(4),a.clan == 0 ? "招待を承認" : confirm == "leave" ?
                            "もう一度押して脱退" : "クランを脱退",confirm == "leave",15);
                    RectFill(133,498,265,43,Panel);
                    Text(146,498,249,43,leagueInput == "" ? "名前または招待する ID" : leagueInput,15,leagueInput == "" ? Muted : Paper);
                    Button(Paste,"貼付",false,14);
                    Button(Rename,"名前変更",false,14);
                    if (a.clan == 0) Button(CreateClan,"クラン作成",false,14);
                    if (a.leader) Button(InviteClan,"ID を招待",false,14);
                    Text(133,543,711,28,"2〜12 文字の英数字・日本語。直接入力は半角英数字、削除は Backspace。",13,Muted);
                }
                else
                {
                    Button(LeagueButton(0),"参加を取り消す",false,16);
                    Text(894,245,251,42,a.queue == 1 ? "個人戦   /   募集中" : "クラン戦   /   募集中",18,Mint);
                    if (room.Count<12)
                    {
                        Button(LeagueButton(2),trial.Fill ? "CPU 補充を取り消す" : $"CPU {12-room.Count} 人を補充して開始",!trial.Fill,16);
                        Text(894,350,251,34,$"補充に同意    {room.FillVotes} / {room.Count} 人",15,Mint);
                    }
                    Text(133,495,728,34,"12 人で自動開始。少人数なら全員が同じ形式に参加し、CPU 補充を選んでください。",15);
                    Text(133,531,718,31,"CPU 戦は履歴のみ保存します。RP とクラン順位は変わりません。",15,Muted);
                }
            }
            Text(133,580,602,42,confirm == "close" ? "募集を終了すると参加者全員が切断されます" : room.LeagueStatus,15,Mint);
            Button(LeagueBack,"設定に戻る",false,16);
            Button(LeaveLeague,confirm == "close" ? "再度押して全員退出" : room.HostingLeague && !room.Relay ? "アカウントを閉じる" : room.HostingLeague ? "解散して退出" : "ルーム退出",confirm=="close",16);
        }
    }
}
