using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Collections;
using Unity.Networking.Transport;
using UnityEngine;
using static Soul.RoomWire;

namespace Soul
{
    internal enum LeagueOp : byte
    {
        Login, Proof, Home, History, Elite, Leaders, Members, Personal, Squad, Cancel,
        Rename, Create, Invite, Join, LeaveClan, Backup
    }

    [Serializable]
    internal sealed class LeagueCard
    {
        public int id, tier, rp, played, top, queue, waiting, clan, invitation, layout, page;
        public string name, title, status, controls, summary;
        public string[] lines;
        public bool more, leader, tutorialDone;
        public int outfit;
    }

    public sealed partial class RoomSession
    {
        const byte LeagueRequest = 9, LeagueResponse = 10;
        const int PageSize = 5;
        readonly Account[] users = new Account[Capacity];
        readonly int[] queues = new int[Capacity];
        readonly Guid[] challenges = new Guid[Capacity];
        readonly double[] nextRequest = new double[Capacity];
        readonly LeagueOp[] tabs = new LeagueOp[Capacity];
        readonly int[] pages = new int[Capacity];
        LeagueStore store;
        int departed;
        bool clanRound;
        string roundKey;
        byte[] signingKey;
        bool openingKey;
        double loginDeadline;
        internal bool Ranked { get; private set; }
        internal LeagueCard Card { get; private set; }
        internal string LeagueStatus { get; private set; } = "";
        internal void EnableLeague(string directory)
        {
            if (Active || store != null) throw new InvalidOperationException();
            store = new LeagueStore(directory);
            Ranked = true;
        }

        // Run the same dedicated simulation as -cityServer. Even the organiser
        // joins as an ordinary authenticated client and consumes one of 12 seats.
        RoomSession leagueHost;
        bool waitingForHost, requireLeague, autoRegister;
        double returnAt;
        internal bool HostingLeague => leagueHost != null;
        internal string KeyPath { get; set; }
        internal string LeagueDirectory { get; set; }

        internal void JoinLeague(string code)
        {
            if (Active) return;
            requireLeague = true;
            Open(false,true,code);
            if (!Active) requireLeague = false;
        }

        internal void HostLeague(bool online)
        {
            if (Active || local.Profile.Code == 0) return;
            leagueHost = new RoomSession(new Trial(local.Tune,new Controls(),code:2),port);
            try
            {
                leagueHost.EnableLeague(LeagueDirectory ?? System.IO.Path.Combine(Application.persistentDataPath,"League"));
                leagueHost.Open(true,online,dedicated:true);
            }
            catch (Exception e)
            {
                Debug.LogWarning("League startup: " + e.GetType().Name);
                Stop("記録を開けません。同じ PC で別のランク戦を開いていないか確認してください");
                return;
            }
            Active = waitingForHost = requireLeague = true;
            autoRegister = !online;
            Relay = online;
            Status = online ? "オンライン募集を準備中…" : "アカウントを準備中…";
        }

        void CloseHostedLeague()
        {
            leagueHost?.Dispose();
            leagueHost = null;
            waitingForHost = requireLeague = autoRegister = false;
            returnAt = 0;
        }

        bool TickHostedLeague(double dt)
        {
            var host = leagueHost;
            host.Update(dt);
            if (!host.Active)
            {
                Stop(host.Status);
                return false;
            }
            if (waitingForHost)
            {
                if (!host.Ready) return false;
                waitingForHost = Active = false;
                Open(false,host.Relay,host.Code);
                return false;
            }
            if (host.Match == null)
            {
                if (host.Connected == Capacity) host.StartMatch();
            }
            else if (host.Match.Finished)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                if (returnAt == 0) returnAt = now + host.ResultsSeconds;
                else if (now >= returnAt)
                {
                    returnAt = 0;
                    host.ReturnToCourse();
                }
            }
            return true;
        }

        void CloseLeague()
        {
            Ranked = false;
            Card = null;
            LeagueStatus = "";
            signingKey = null;
            loginDeadline = 0;
            openingKey = false;
            Array.Clear(users,0,Capacity);
            Array.Clear(challenges,0,Capacity);
            ClearRound();
            store?.Dispose();
            store = null;
        }

        void ClearRound()
        {
            roundKey = null;
            departed = 0;
            Array.Clear(queues,0,Capacity);
        }

        void LeagueDeparture(int id)
        {
            if (!Ranked) return;
            if (match != null && !match.Finished) departed |= 1 << id;
            else users[id] = null;
            queues[id] = pages[id] = 0;
            tabs[id] = LeagueOp.Home;
            challenges[id] = Guid.Empty;
            nextRequest[id] = 0;
            if (match == null)
                foreach (var peer in peers)
                    if (users[peer.Value.Id] != null) Reply(peer.Key,peer.Value.Id,"");
        }

        bool PrepareLeague(out int plan, bool fill)
        {
            plan = -1;
            if (!fill && Connected!=Capacity) return false;
            int mode = queues.FirstOrDefault(q => q!=0);
            if (mode==0) return false;
            for (int i=0;i<Capacity;i++)
                if (players[i]!=null && (queues[i]!=mode || users[i]==null)) return false;
            clanRound = mode==2;
            plan = fill ? Season.TeamsWithCpu(users,clanRound,store.Rules) : Season.Teams(users,clanRound,store.Rules);
            if (plan < 0) return false;
            roundKey = Guid.NewGuid().ToString("N");
            return true;
        }

        void SaveResult()
        {
            foreach (var saved in reserved.Values) departed |= 1 << saved.Seat.Id;
            if (!store.Data.Settle(roundKey,users,match,clanRound,departed,store.Rules,CpuCount>0)) return;
            store.Save();
            Array.Clear(queues,0,Capacity);
            foreach (var pair in peers)
            {
                int id = pair.Value.Id;
                tabs[id] = LeagueOp.History;
                pages[id] = 0;
                Reply(pair.Key,id,CpuCount>0 ? "CPU戦を履歴に保存しました。RP・クラン順位は変わりません" : "試合結果を保存しました");
            }
            for (int i = 0; i < Capacity; i++) if (players[i] == null) users[i] = null;
        }

        // A client can ask for a page or a lobby action. It never submits points or results.
        internal void Request(LeagueOp op, string text = "", byte[] testKey = null)
        {
            if (!Ready || Host || !Ranked || Reconnecting || match != null) return;
            if (op==LeagueOp.Cancel) local.Fill = false;
            if (op == LeagueOp.Login)
            {
                if (openingKey || Card != null || loginDeadline > 0) return;
                LeagueStatus = "認証中…";
                if (testKey == null) { OpenKey(generation); return; }
                signingKey = testKey;
            }
            if (op == LeagueOp.Proof) return;
            if (op == LeagueOp.Backup) text = local.Bindings.Serialize();
            SendRequest(op,Encoding.UTF8.GetBytes(text));
        }

        async void OpenKey(int attempt)
        {
            openingKey = true;
            try
            {
                string path = KeyPath ?? PlayerKey.Location;
                var key = await System.Threading.Tasks.Task.Run(() => PlayerKey.Load(path));
                if (generation != attempt || !Ready || !Ranked) return;
                signingKey = key;
                SendRequest(LeagueOp.Login,Array.Empty<byte>());
            }
            catch (Exception) { if (generation == attempt) LeagueStatus = "アカウント鍵を開けません"; }
            finally { if (generation == attempt) openingKey = false; }
        }

        void EndLogin(string message)
        {
            signingKey = null;
            loginDeadline = 0;
            LeagueStatus = message;
        }

        void SendRequest(LeagueOp op, byte[] payload)
        {
            if (payload.Length > 940 || driver.BeginSend(reliable,server,out var w) != 0)
            {
                EndLogin("送信できませんでした。再試行してください");
                return;
            }
            if (op == LeagueOp.Login) loginDeadline = Time.realtimeSinceStartupAsDouble + 12;
            w.WriteByte(LeagueRequest);
            w.WriteByte((byte)op);
            foreach (byte b in payload) w.WriteByte(b);
            Send(ref w);
        }

        static byte[] ReadRemaining(ref DataStreamReader data)
        {
            var bytes = new byte[data.Length-data.GetBytesRead()];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = data.ReadByte();
            return bytes;
        }

        void ReadLeague(ref DataStreamReader data)
        {
            if (data.Length < 3 || data.Length > 1160) return;
            byte type = data.ReadByte();
            var bytes = ReadRemaining(ref data);
            if (type == 1 && bytes.Length == 16 && signingKey != null)
            {
                try
                {
                    byte[] proof = PlayerKey.Sign(signingKey,new Guid(bytes),session);
                    SendRequest(LeagueOp.Proof,proof.Concat(Encoding.UTF8.GetBytes(local.Bindings.Serialize())).ToArray());
                }
                catch (Exception) { EndLogin("鍵を確認してください"); }
                finally { signingKey = null; }
                return;
            }
            if (type != 0) return;
            loginDeadline = 0;
            signingKey = null;
            try
            {
                var card = JsonUtility.FromJson<LeagueCard>(Encoding.UTF8.GetString(bytes));
                if (card == null || card.lines == null || card.lines.Length > PageSize) return;
                Card = card.id > 0 ? card : null;
                LeagueStatus = card.status;
            }
            catch (ArgumentException) { LeagueStatus = "ランク情報の読み込みに失敗しました"; }
        }

        void Respond(NetworkConnection c, byte type, byte[] bytes)
        {
            if (bytes.Length > 1158 || driver.BeginSend(reliable,c,out var w) != 0) return;
            w.WriteByte(LeagueResponse);
            w.WriteByte(type);
            foreach (byte b in bytes) w.WriteByte(b);
            Send(ref w);
        }

        static bool ValidName(string text) => text.Length >= 2 && text.Length <= 12 &&
            text.All(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_');

        void HandleLeague(NetworkConnection c, int id, ref DataStreamReader data, double now)
        {
            if (match != null || data.Length < 2 || data.Length > 942) return;
            var op = (LeagueOp)data.ReadByte();
            var bytes = ReadRemaining(ref data);
            var season = store.Data;
            var user = users[id];
            if (user == null)
            {
                if (op == LeagueOp.Login && now >= nextRequest[id])
                {
                    challenges[id] = Guid.NewGuid();
                    nextRequest[id] = now+1;
                    Respond(c,1,challenges[id].ToByteArray());
                }
                else if (op == LeagueOp.Login) Reply(c,id,"少し待ってからもう一度お試しください");
                else if (op == LeagueOp.Proof && bytes.Length > 512)
                {
                    string identity = PlayerKey.Verify(challenges[id],identities[(byte)id],bytes.Take(512).ToArray());
                    challenges[id] = Guid.Empty;
                    if (identity == null || users.Any(u => u?.identity == identity))
                    {
                        Reply(c,id,identity == null ? "認証できません" : "このアカウントは参加中です");
                        return;
                    }
                    string prefs = Controls.Parse(Encoding.UTF8.GetString(bytes,512,bytes.Length-512)).Serialize();
                    bool created = !season.accounts.Any(a => a.identity == identity);
                    users[id] = season.Login(identity,players[id].Powers.Layout,prefs,players[id].Outfit,players[id].TutorialDone);
                    tabs[id] = LeagueOp.Home;
                    store.Save();
                    Reply(c,id,created ? "アカウントを作成しました" : "ログインしました");
                }
                return;
            }
            if (op < LeagueOp.Home || op > LeagueOp.Backup) return;
            string value = Encoding.UTF8.GetString(bytes);
            string message = "";
            bool changed = false;
            if (op <= LeagueOp.Members)
            {
                tabs[id] = op;
                pages[id] = int.TryParse(value,out int page) ? Mathf.Clamp(page,0,10000) : 0;
            }
            else if (op == LeagueOp.Cancel) queues[id] = 0;
            else if (queues[id] != 0) message = "先にマッチングを取り消してください";
            else if (op == LeagueOp.Personal || op == LeagueOp.Squad)
            {
                int q = op == LeagueOp.Personal ? 1 : 2;
                if (user.suspendedUntil > DateTime.UtcNow.Ticks) message = "途中離脱のため一時的に参加できません";
                else if (queues.Any(v => v != 0 && v != q)) message = "他の対戦形式で募集中です";
                else if (q == 2 && user.clan == 0) message = "クランへの所属が必要です";
                else if (q == 2 && Enumerable.Range(0,Capacity).Count(i => queues[i] == 2 && users[i].clan == user.clan) >= 3)
                    message = "同じクランは 3 人までです";
                else if (q == 2 && !Enumerable.Range(0,Capacity).Any(i => queues[i] == 2 && users[i].clan == user.clan) &&
                         Enumerable.Range(0,Capacity).Where(i => queues[i] == 2).Select(i => users[i].clan).Distinct().Count() == 4)
                    message = "参加クランは 4 組までです";
                else if (q == 1 && Enumerable.Range(0,Capacity).Any(i => queues[i] == 1 &&
                    Math.Abs(users[i].standing.tier-user.standing.tier) > store.Rules.spread)) message = "参加可能なランク帯を超えています";
                else queues[id] = q;
            }
            else
            {
                switch (op)
                {
                    case LeagueOp.Rename:
                        if (ValidName(value)) { user.name = value; changed = true; }
                        break;
                    case LeagueOp.Create: changed = ValidName(value) && season.Create(user,value); break;
                    case LeagueOp.Invite: changed = int.TryParse(value,out int target) && season.Invite(user,target); break;
                    case LeagueOp.Join: changed = season.Join(user); break;
                    case LeagueOp.LeaveClan: changed = season.Leave(user); break;
                    case LeagueOp.Backup:
                        user.layout = players[id].Powers.Layout;
                        user.outfit = players[id].Outfit;
                        user.controls = Controls.Parse(value).Serialize();
                        changed = true;
                        break;
                }
                if (changed) { store.Save(); message = "保存しました"; }
                else message = "名前・ID・所属・権限を確認してください";
            }
            if (changed || op == LeagueOp.Cancel || op == LeagueOp.Personal || op == LeagueOp.Squad)
                foreach (var peer in peers)
                    if (peer.Value.Id != id && users[peer.Value.Id] != null) Reply(peer.Key,peer.Value.Id,"");
            Reply(c,id,message);
        }

        void Reply(NetworkConnection c, int id, string message)
        {
            var a = users[id];
            var card = new LeagueCard { status = message, lines = Array.Empty<string>() };
            if (a != null)
            {
                var rules = store.Rules;
                var db = store.Data;
                card.id = a.id;
                card.name = a.name;
                card.tier = a.standing.tier;
                card.rp = a.standing.rp;
                card.played = a.standing.played;
                card.top = a.standing.top;
                card.queue = queues[id];
                card.waiting = queues.Count(q => q != 0);
                card.clan = a.clan;
                card.invitation = a.invitation;
                card.layout = a.layout;
                card.outfit = a.outfit;
                card.tutorialDone = a.tutorialDone;
                card.controls = a.controls;
                card.summary = rules.Label(card.tier);
                card.page = pages[id];
                var clan = db.clans.Find(g => g.id == a.clan);
                card.leader = clan?.leader == a.id;
                IEnumerable<string> lines;
                switch (tabs[id])
                {
                    case LeagueOp.Elite:
                        card.title = "エリート 3   /   個人ランキング";
                        lines = db.Elite().Select((u,i) => $"{i+1} 位     {u.name}    #{u.id}     {u.standing.rp} RP");
                        break;
                    case LeagueOp.Leaders:
                        card.title = "認定クラン   /   ランキング";
                        lines = db.Board(rules).Select((g,i) => $"{i+1} 位     {g.name}     {g.games} 戦     平均 {g.Rating:F2} pt");
                        break;
                    case LeagueOp.Members:
                        card.title = clan == null ? "クラン未所属" :
                            $"{clan.name}    {clan.games} 戦    平均 {clan.Rating:F2} pt    " +
                            (clan.games < rules.certification ? "未認定" : "認定");
                        lines = db.Members(a.clan).Select(u => $"#{u.id}     {u.name}    " + (u.id == clan.leader ? "リーダー" : ""));
                        break;
                    case LeagueOp.History:
                        card.title = "対戦履歴   /   新しい順";
                        lines = a.history.AsEnumerable().Reverse().Select(h =>
                            (h.cpu ? "CPU " : "") + (h.clan > 0 ? "クラン" : "個人") + (h.left ? "    途中離脱" : $"    {h.rank} 位") +
                            $"    {h.points} pt    " + (h.delta == 0 ? "" : $"{h.delta:+0;-0} RP"));
                        break;
                    default:
                        card.title = "アカウント   /   戦績";
                        var invitation = db.clans.Find(g => g.id == a.invitation);
                        lines = new[] {
                            $"対人 {a.history.Count(h => !h.cpu)} 戦    1 位 {a.wins} 回    離脱 {a.exits} 回    CPU {a.history.Count(h => h.cpu)} 戦",
                            $"個人セット    {card.played} / 3 戦      2 位以内 {card.top} 回",
                            "所属    " + (clan?.name ?? "なし"),
                            "招待    " + (invitation?.name ?? "なし"),
                            $"保存した外見    {a.outfit+1:D4}      チュートリアル    {(a.tutorialDone ? "完了" : "未完了")}"
                        };
                        break;
                }
                var chunk = lines.Skip(PageSize*card.page).Take(PageSize+1).ToArray();
                card.more = chunk.Length > PageSize;
                card.lines = chunk.Take(PageSize).ToArray();
            }
            Respond(c,0,Encoding.UTF8.GetBytes(JsonUtility.ToJson(card)));
        }

    }
}
