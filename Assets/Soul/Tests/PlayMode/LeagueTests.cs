using System;
using System.IO;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Soul.Tests
{
    public class LeagueTests
    {
        static string Temporary() => Path.Combine(Application.temporaryCachePath,"LeagueTests",Guid.NewGuid().ToString("N"));
        static SeasonRules Rules => JsonUtility.FromJson<SeasonRules>(Resources.Load<TextAsset>("Season").text);
        static Tuning Tuning() => new Tuning(Resources.Load<TextAsset>("Movement").text, Resources.Load<TextAsset>("Abilities").text);
        static Account[] Register(Season db) => Enumerable.Range(1,12).Select(i =>
            db.Login("test"+i,Loadout.Initial,new Controls().Serialize())).ToArray();

        [Test]
        public void MarginsIgnoreTiesAndRespectBothCaps()
        {
            var s = new Standing { rp = 50 };
            var r = Rules;
            Assert.IsTrue(r.Valid());
            Assert.Zero(s.Record(new[]{7,7,4,2},0,r));
            Assert.AreEqual(3,s.adjustment);
            s.Record(new[]{3,3,3,3},2,r);
            Assert.AreEqual(3,s.adjustment);
            Assert.AreEqual(21,s.Record(new[]{7,5,3,3},3,r));
            Assert.AreEqual(71,s.rp);
            Assert.Zero(s.played);
            int Set(int win, int loss, bool positive)
            {
                var good = new[]{win,0,0,0};
                var bad = new[]{loss,loss,loss,0};
                s.Record(good,0,r);
                s.Record(bad,3,r);
                return positive ? s.Record(good,0,r) : s.Record(bad,3,r);
            }
            Assert.AreEqual(40,Set(15,1,true));
            Assert.AreEqual(10,Set(1,15,true));
            Assert.AreEqual(-10,Set(15,1,false));
            Assert.AreEqual(-40,Set(1,15,false));
        }

        [Test]
        public void PromotionProtectionAndEliteLeaderboard()
        {
            var db = new Season();
            var seats = Register(db);
            var r = Rules;
            var s = seats[0].standing;
            s.tier = 2; s.rp = 91;
            s.Apply(20,r);
            Assert.AreEqual("ブロンズ1",r.Label(s.tier));
            Assert.AreEqual(11,s.rp);
            s.Apply(-20,r);
            Assert.AreEqual(3,s.tier);
            Assert.Zero(s.rp);
            s.Apply(-20,r);
            Assert.AreEqual(2,s.tier);
            Assert.AreEqual(r.afterDrop,s.rp);
            s.tier = 0; s.rp = 0;
            s.Apply(-20,r); s.Apply(-20,r);
            Assert.Zero(s.tier);
            s.tier = 19; s.rp = 99;
            for (int i = 0; i < 8; i++) s.Apply(40,r);
            Assert.AreEqual(20,s.tier);
            Assert.AreEqual(319,s.rp);
            seats[3].standing.tier = 20;
            Assert.AreSame(seats[0],db.Elite().First());
        }

        [Test]
        public void ClansHaveFiveSeatsAndTransferLeadership()
        {
            var db = new Season();
            var a = Register(db);
            Assert.IsTrue(db.Create(a[0],"Aster"));
            Assert.IsFalse(db.Create(a[1],"ASTER"));
            for (int i = 1; i < 5; i++)
            {
                Assert.IsTrue(db.Invite(a[0],a[i].id));
                Assert.IsTrue(db.Join(a[i]));
            }
            Assert.IsFalse(db.Invite(a[0],a[5].id));
            Assert.IsTrue(db.Leave(a[0]));
            Assert.AreEqual(a[1].id,db.clans[0].leader);
            Assert.AreEqual(4,db.Members(a[1].clan).Count());
        }

        static CityMatch Finish(int plan)
        {
            var m = new CityMatch(22,4095,plan);
            m.Kills[0] = 6; m.Kills[1] = 4; m.Kills[2] = 2;
            Assert.IsTrue(m.Apply(0,0,new ulong[District.DamageWords],true));
            return m;
        }

        [Test]
        public void ClanScoreIsCountedOnceAndSeparatelyFromPersonal()
        {
            var db = new Season();
            var a = Register(db);
            var r = Rules;
            Assert.AreEqual(-1,Season.Teams(a,true,r));
            for (int i = 0; i < 12; i += 3)
            {
                Assert.IsTrue(db.Create(a[i],"Squad"+i));
                for (int j = 1; j <= 2; j++)
                {
                    db.Invite(a[i],a[i+j].id);
                    db.Join(a[i+j]);
                }
            }
            int plan = Season.Teams(a,true,r);
            Assert.GreaterOrEqual(plan,0);
            var m = Finish(plan);
            Assert.AreEqual(m.Team(0),m.Team(2));
            Assert.AreNotEqual(m.Team(2),m.Team(3));
            for (int i = 0; i < 9; i++) Assert.IsTrue(db.Settle(i.ToString(),a,m,true,0,r));
            Assert.IsEmpty(db.Board(r));
            Assert.IsTrue(db.Settle("final",a,m,true,0,r));
            Assert.IsFalse(db.Settle("final",a,m,true,0,r));
            Assert.AreEqual(10,db.Board(r).First().games);
            Assert.AreEqual(6,db.Board(r).First().Rating);
            Assert.Zero(a[0].standing.played);
            Assert.Zero(a[0].standing.rp);
        }

        [Test]
        public void PersonalProgressPersistsAndExitsCannotEarnPoints()
        {
            string path = Temporary();
            for (int i = 0; i < 3; i++)
            {
                using var store = new LeagueStore(path);
                var a = Register(store.Data);
                Assert.AreEqual(i,a[0].standing.played);
                var m = Finish(Season.Teams(a,false,store.Rules));
                Assert.IsTrue(store.Data.Settle("round"+i,a,m,false,2,store.Rules));
                Assert.Zero(a[1].history.Last().points);
                Assert.AreEqual(-store.Rules.penalty,a[1].history.Last().delta);
                Assert.Zero(a[1].standing.played);
                store.Save();
            }
            using var restored = new LeagueStore(path);
            var owner = restored.Data.accounts.First();
            Assert.AreEqual(26,owner.standing.rp);
            Assert.AreEqual(3,owner.history.Count);
            Assert.AreEqual(3,restored.Data.accounts[1].exits);
            Assert.AreEqual(12,restored.Data.accounts.Count);
        }

        [Test]
        public void ClanFillPreservesGroupsAndDoesNotInventAccounts()
        {
            var db = new Season();
            var seats = Register(db);
            for (int i=0;i<12;i++)
            {
                if (i%3==0) seats[i] = null;
                else seats[i].clan = 1+i/3;
            }
            int plan = Season.TeamsWithCpu(seats,true,Rules);
            Assert.GreaterOrEqual(plan,0);
            var match = new CityMatch(17,4095,plan);
            for (int i=0;i<4;i++) Assert.AreEqual(match.Team(i*3+1),match.Team(i*3+2));
            Assert.AreEqual(4,seats.Count(a => a==null));
        }

        [UnityTest]
        public IEnumerator RankedFillRequiresConsentAndSeparatesCpuHistory()
        {
            var path = Temporary();
            var tune = Tuning();
            RoomSession NewRoom() => new RoomSession(new Trial(tune,new Controls(),code:2),18008);
            using var server = NewRoom();
            using var a = NewRoom();
            using var b = NewRoom();
            IEnumerator Wait(Func<bool> done)
            {
                double limit = Time.realtimeSinceStartupAsDouble+10;
                while (!done() && Time.realtimeSinceStartupAsDouble<limit)
                {
                    server.Update(.016);
                    a.Update(.016);
                    if (b.Active) b.Update(.016);
                    yield return null;
                }
                Assert.IsTrue(done(),a.Status+" "+a.LeagueStatus+" "+b.LeagueStatus);
            }
            server.EnableLeague(path);
            server.Open(true,false,dedicated:true);
            a.Open(false,false,server.Code);
            b.Open(false,false,server.Code);
            yield return Wait(() => a.Ready && b.Ready);
            a.Request(LeagueOp.Login,"",PlayerKey.Create());
            b.Request(LeagueOp.Login,"",PlayerKey.Create());
            yield return Wait(() => a.Card!=null && b.Card!=null);
            a.Request(LeagueOp.Personal);
            b.Request(LeagueOp.Personal);
            yield return Wait(() => a.Card.waiting==2 && b.Card.waiting==2);
            a.ToggleFill();
            yield return Wait(() => b.FillVotes==1);
            Assert.IsNull(server.Match);
            b.ToggleFill();
            yield return Wait(() => a.Match!=null && b.Match!=null);
            Assert.AreEqual(10,a.CpuCount);
            void Finish()
            {
                for (int i=0;i<12;i++)
                    if (server.Match.Team(i)!=server.Match.Team(a.Self)) server.Player(i).Body.Spend(server.Player(i).Body.Remaining);
            }
            Finish();
            yield return Wait(() => a.Match.Finished && b.Match.Finished && a.Card.queue==0);
            server.ReturnToCourse();
            yield return Wait(() => a.Match==null && b.Match==null);
            b.Stop();
            yield return Wait(() => a.Count==1);
            a.Request(LeagueOp.Create,"Solo");
            yield return Wait(() => a.Card.leader);
            a.Request(LeagueOp.Squad);
            yield return Wait(() => a.Card.queue==2);
            a.ToggleFill();
            yield return Wait(() => a.Match!=null);
            Assert.AreEqual(11,a.CpuCount);
            Finish();
            yield return Wait(() => a.Match.Finished && a.Card.queue==0);
            server.Stop();
            using var saved = new LeagueStore(path);
            Assert.AreEqual(2,saved.Data.accounts.Count);
            var account = saved.Data.accounts.Single(u => u.id==a.Card.id);
            Assert.AreEqual(2,account.history.Count);
            Assert.IsTrue(account.history.All(h => h.cpu));
            Assert.Zero(account.standing.played);
            Assert.Zero(saved.Data.clans.Single().games);
        }

        [UnityTest]
        public IEnumerator DedicatedLeagueAuthenticatesTwelveSavesAndRestores()
        {
            string directory = Temporary();
            var tune = Tuning();
            var keys = new byte[12][];
            var prepare = Task.Run(() => System.Threading.Tasks.Parallel.For(0,12,
                new ParallelOptions { MaxDegreeOfParallelism = 3 },i => keys[i] = PlayerKey.Create()));
            while (!prepare.IsCompleted) yield return null;
            if (prepare.IsFaulted) throw prepare.Exception;
            Guid nonce = Guid.NewGuid(), session = Guid.NewGuid();
            var proof = PlayerKey.Sign(keys[0],nonce,session);
            Assert.IsNotNull(PlayerKey.Verify(nonce,session,proof));
            Assert.IsNull(PlayerKey.Verify(Guid.NewGuid(),session,proof));
            Assert.IsNull(PlayerKey.Verify(nonce,Guid.NewGuid(),proof));
            const ushort port = 18006;
            RoomSession NewRoom(int outfit = 0) => new RoomSession(new Trial(tune,new Controls(),code:2) { Outfit = outfit, TutorialDone = outfit != 0 },port);
            using var server = NewRoom();
            var clients = new RoomSession[12];
            IEnumerator Wait(Func<bool> check)
            {
                double until = Time.realtimeSinceStartupAsDouble+20;
                while (!check() && Time.realtimeSinceStartupAsDouble < until)
                {
                    server.Update(.016);
                    foreach (var c in clients) c?.Update(.016);
                    yield return null;
                }
                Assert.IsTrue(check(),string.Join(" / ",clients.Where(x => x != null).Select(x => x.Status+" "+x.LeagueStatus)));
            }
            try
            {
                server.EnableLeague(directory);
                server.Open(true,false,dedicated:true);
                for (int i = 0; i < 12; i++)
                {
                    clients[i] = NewRoom(31+i);
                    clients[i].Open(false,false,server.Code);
                }
                yield return Wait(() => clients.All(c => c.Ready && c.Ranked));
                server.StartMatch();
                Assert.IsNull(server.Match);
                for (int i = 0; i < 12; i++) clients[i].Request(LeagueOp.Login,"",keys[i]);
                yield return Wait(() => clients.All(c => c.Card != null));
                var p = clients[0];
                int accountId = p.Card.id;
                p.Request(LeagueOp.Rename,"KAZE");
                yield return Wait(() => p.Card.name == "KAZE");
                p.Request(LeagueOp.Create,"South");
                yield return Wait(() => p.Card.leader);
                p.Request(LeagueOp.Invite,clients[1].Card.id.ToString());
                yield return Wait(() => clients[1].Card.invitation != 0);
                clients[1].Request(LeagueOp.Join);
                yield return Wait(() => clients[1].Card.clan == p.Card.clan);
                for (int round = 0; round < 3; round++)
                {
                    foreach (var c in clients) c.Request(LeagueOp.Personal);
                    yield return Wait(() => clients.All(c => c.Card.waiting == 12));
                    server.StartMatch();
                    yield return Wait(() => clients.All(c => c.Match != null));
                    var match = server.Match;
                    Assert.AreEqual(match.Team(p.Self),p.Match.Team(p.Self));
                    for (int i = 0; i < 12; i++)
                        if (match.Team(i) != match.Team(p.Self)) server.Player(i).Body.Spend(server.Player(i).Body.Remaining);
                    yield return Wait(() => clients.All(c => c.Match.Finished && c.Card.queue == 0));
                    server.ReturnToCourse();
                    yield return Wait(() => clients.All(c => c.Match == null));
                }
                Assert.AreEqual(38,p.Card.rp);
                int rp = p.Card.rp;
                for (int i = 0; i < 12; i += 3)
                {
                    var lead = clients[i];
                    if (i != 0)
                    {
                        lead.Request(LeagueOp.Create,"Team"+i);
                        yield return Wait(() => lead.Card.leader);
                    }
                    for (int j = 1; j <= 2; j++)
                    {
                        var member = clients[i+j];
                        if (lead.Card.clan == member.Card.clan) continue;
                        lead.Request(LeagueOp.Invite,member.Card.id.ToString());
                        yield return Wait(() => member.Card.invitation == lead.Card.clan);
                        member.Request(LeagueOp.Join);
                        yield return Wait(() => member.Card.clan == lead.Card.clan);
                    }
                }
                foreach (var c in clients) c.Request(LeagueOp.Squad);
                yield return Wait(() => clients.All(c => c.Card.waiting == 12));
                server.StartMatch();
                yield return Wait(() => clients.All(c => c.Match != null));
                for (int i = 0; i < 12; i++)
                    Assert.AreEqual(p.Match.Team(clients[i-i%3].Self),p.Match.Team(clients[i].Self));
                int leaver = clients[11].Card.id;
                clients[11].Stop();
                yield return Wait(() => server.Count == 11);
                for (int i = 3; i < 11; i++)
                {
                    var body = server.Player(clients[i].Self).Body;
                    body.Spend(body.Remaining);
                }
                yield return Wait(() => p.Match.Finished && p.Card.queue == 0);
                Assert.AreEqual(rp,p.Card.rp);
                foreach (var c in clients) c.Stop();
                Array.Clear(clients,0,clients.Length);
                server.Stop();
                using (var file = new LeagueStore(directory))
                {
                    Assert.IsTrue(file.Data.accounts.Find(a => a.id == leaver).history.Last().left);
                    Assert.IsTrue(file.Data.clans.All(g => g.games == 1));
                }
                server.EnableLeague(directory);
                server.Open(true,false,dedicated:true);
                var fresh = clients[0] = NewRoom();
                fresh.Open(false,false,server.Code);
                yield return Wait(() => fresh.Ready);
                fresh.Request(LeagueOp.Login,"",keys[0]);
                yield return Wait(() => fresh.Card != null);
                Assert.AreEqual(accountId,fresh.Card.id);
                Assert.AreEqual(31,fresh.Card.outfit);
                Assert.IsTrue(fresh.Card.tutorialDone);
                Assert.AreEqual(rp,fresh.Card.rp);
                Assert.AreEqual("KAZE",fresh.Card.name);
                Assert.IsTrue(fresh.Card.leader);
            }
            finally { foreach (var c in clients) c?.Dispose(); }
        }
    }
}
