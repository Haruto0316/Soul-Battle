using System;
using System.Collections;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.TestTools;

namespace Soul.Tests
{
    public sealed class TeamTests
    {
        RoomSession[] all;
        RoomSession Host => all[0];

        IEnumerator StartRoom(ushort port)
        {
            var tune = new Tuning(Resources.Load<TextAsset>("Movement").text, Resources.Load<TextAsset>("Abilities").text);
            all = new RoomSession[5];
            for (int i = 0; i < all.Length; i++)
            {
                all[i] = new RoomSession(new Trial(tune,new Controls(),code:(byte)(i+1)),port);
                all[i].Open(i == 0,false,Host.Code);
                int n = i;
                yield return Pump(() => all[n].Ready && all[n].Self == n);
            }
            Host.StartMatch();
            yield return Pump(() => Array.TrueForAll(all,r => r.Match != null));
        }

        [TearDown]
        public void Dispose()
        {
            if (all != null) foreach (var r in all) r?.Dispose();
        }

        IEnumerator Pump(Func<bool> done)
        {
            double until = Time.realtimeSinceStartupAsDouble + 8;
            while (!done() && Time.realtimeSinceStartupAsDouble < until)
            {
                foreach (var room in all) room?.Update(.016);
                yield return null;
            }
            Assert.IsTrue(done(), "Room state did not converge");
        }

        [Test]
        public void RejoinHandshakeBelongsToOneRound()
        {
            Guid token = Guid.NewGuid();
            var bytes = new DataStreamWriter(64,Allocator.Temp);
            RoomWire.WriteHello(ref bytes,"123456",token,4,Loadout.Initial,51,1234,true);
            bool Accepted(int expected)
            {
                var data = new DataStreamReader(bytes.AsNativeArray());
                Assert.AreEqual(RoomWire.Hello,data.ReadByte());
                return RoomWire.Accept(ref data,"123456",expected,out Guid session,out byte profile,out int layout,out int outfit,out bool taught)
                    && session == token && outfit == 1234 && taught && profile == 4 && layout == Loadout.Initial;
            }
            Assert.IsFalse(Accepted(0));
            Assert.IsFalse(Accepted(50));
            Assert.IsTrue(Accepted(51));
        }

        [UnityTest]
        public IEnumerator SpectatorsSwitchBetweenLivingTeammatesOnly()
        {
            yield return StartRoom(17990);
            var r = all[2];
            Assert.IsNull(r.Spectate());
            Host.Match.Contact(Host.Player(1),Host.Player(2),1000,Module.Drive);
            yield return Pump(() => r.Player(2).Body.Out);
            Assert.IsFalse(r.CanWatch(1));
            Assert.IsFalse(r.CanWatch(2));
            Assert.AreSame(r.Player(4),r.Spectate());
            Assert.AreSame(r.Player(0),r.Spectate(1));
            Assert.AreSame(r.Player(4),r.Spectate(-1));
            Host.Match.Contact(Host.Player(1),Host.Player(4),1000,Module.Drive);
            yield return Pump(() => r.Player(4).Body.Out);
            Assert.AreSame(r.Player(0),r.Spectate());
        }

        [UnityTest]
        public IEnumerator VoiceChecksSenderTeamMuteBlockAndReportEvenAfterElimination()
        {
            yield return StartRoom(17991);
            int[] heard = new int[all.Length];
            byte[] tone = new byte[RoomSession.Frame];
            for (int i = 0; i < tone.Length; i++)
            {
                float sample = Mathf.Sin(i*.25f)*.8f;
                tone[i] = TeamAudio.Encode(sample);
                Assert.AreEqual(sample,TeamAudio.Decode(tone[i]),.009);
            }
            for (int i = 0; i < all.Length; i++)
            {
                int index = i;
                Assert.AreEqual(RoomSession.Mic.Off,all[i].MicrophoneMode);
                all[i].AudioFrame += (from, bytes) =>
                {
                    Assert.AreEqual(2,from);
                    CollectionAssert.AreEqual(tone,bytes);
                    heard[index]++;
                };
            }
            var sender = all[2];
            Host.Match.Contact(Host.Player(1),Host.Player(2),1000,Module.Drive);
            yield return Pump(() => sender.Player(2).Body.Out);
            sender.MicrophoneMode = RoomSession.Mic.Push;
            sender.Transmit(tone);
            yield return Pump(() => heard[4] == 1);
            CollectionAssert.AreEqual(new[] {1,0,0,0,1},heard);
            all[4].Muted[2] = true;
            sender.Transmit(tone);
            yield return Pump(() => heard[0] == 2);
            all[4].Moderate(2,false);
            all[4].Moderate(2,true);
            yield return Pump(() => Host.Reports[4] == 4);
            Assert.AreEqual(1,heard[4]);
            all[4].Muted[2] = false;
            sender.Transmit(tone);
            yield return Pump(() => heard[0] == 3);
            // Wait for the host to process the frame before lifting the block.
            for (int i = 0; i < 4; i++)
            {
                foreach (var r in all) r.Update(.016);
                yield return null;
            }
            Assert.AreEqual(1,heard[4]);
            all[4].Moderate(2,false);
            yield return Pump(() => { sender.Transmit(tone); return heard[4] >= 2; });
            Assert.Zero(heard[1]+heard[3]);
            all[4].Moderate(3,true);
            Assert.IsFalse(all[4].Reported(3));
        }

        [UnityTest]
        public IEnumerator ServerLossOffersRecoveryWithoutAwardingResults()
        {
            yield return StartRoom(17994);
            var guest = all[2];
            Host.Stop();
            yield return Pump(() => guest.Reconnecting);
            Assert.IsFalse(guest.Match.Finished);
            guest.Update(0);
            Assert.IsTrue(guest.Active);
            guest.Stop();
            Assert.IsNull(guest.Match);
            Assert.IsFalse(guest.Ready);
        }

        [UnityTest]
        public IEnumerator RejoinRestoresSeatAndExpiryReleasesIt()
        {
            yield return StartRoom(17992);
            var guest = all[2];
            var body = Host.Player(2);
            Host.Match.Break(100);
            Host.Match.Contact(Host.Player(1),body,12,Module.Sensor);
            int amount = body.Body.Remaining;
            int seed = Host.Match.Seed;
            guest.ConnectionLost(Time.realtimeSinceStartupAsDouble);
            yield return Pump(() => Host.Connected == 4);
            Assert.AreEqual(5, Host.Count);
            Assert.IsFalse(guest.Player(2).Equip(Loadout.Replace(Loadout.Initial,0,Ability.Blade)));
            using var outsider = new RoomSession(new Trial(body.Tune,new Controls(),code:3),17992);
            outsider.Open(false,false,Host.Code);
            yield return Pump(() => { outsider.Update(.016); return !outsider.Active; });
            yield return Pump(() => !guest.Reconnecting && Host.Connected == 5);
            Assert.AreSame(body,Host.Player(2));
            Assert.AreEqual(2,guest.Self);
            Assert.AreEqual(seed,guest.Match.Seed);
            Assert.IsTrue(guest.Match.Removed(100));
            Assert.AreEqual(amount,guest.Player(2).Body.Remaining);
            guest.ConnectionLost(Time.realtimeSinceStartupAsDouble);
            yield return Pump(() => Host.Connected == 4);
            Host.ExpireSeats(double.PositiveInfinity);
            yield return Pump(() => !guest.Active);
            Assert.IsNull(Host.Player(2));
            Assert.Zero(Host.Match.Alive & 4);
        }
    }
}
