using System.Collections;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.TestTools;

namespace Soul.Tests
{
    public class RoomTests
    {
        static Trial Create() => new Trial(new Tuning(Resources.Load<TextAsset>("Movement").text,
            Resources.Load<TextAsset>("Abilities").text), new Controls());

        static IEnumerator Pump(RoomSession host, RoomSession guest, System.Func<bool> done)
        {
            double until = Time.realtimeSinceStartupAsDouble + 12;
            while (!done() && Time.realtimeSinceStartupAsDouble < until)
            {
                host.Update(.016);
                guest.Update(.016);
                yield return null;
            }
            Assert.IsTrue(done(), $"{host.Status} ({host.Count}) / {guest.Status} ({guest.Count})");
        }

        [Test]
        public void StaleOrInvalidControlsDoNotReplaceValidInput()
        {
            var source = Create();
            var seat = new RoomWire.Seat(1, source.Tune, 0, 2);
            void Input(uint number, int forward, double arrival)
            {
                var bytes = new DataStreamWriter(RoomWire.ControlBytes, Allocator.Temp);
                RoomWire.WriteControl(ref bytes, number, new InputFrame { Forward = forward }, source.Player, 0, 0, 1.6f, new byte[7]);
                var data = new DataStreamReader(bytes.AsNativeArray());
                Assert.AreEqual(RoomWire.Control, data.ReadByte());
                seat.Receive(ref data, arrival);
            }
            Input(2, 1, 1);
            Input(1, -1, 1.1);
            Input(2, -1, 1.2);
            Input(3, 2, 1.3);
            seat.Tick(1.31, .4);
            Assert.Greater(seat.Game.Player.Position.Z, 0);
            Assert.AreEqual(1, seat.Received);
            seat.Tick(1.42, .4);
            Assert.AreEqual(0, seat.Game.Player.Speed);
        }

        [UnityTest]
        public IEnumerator GuestEquipmentOptionsDriveHostSimulation()
        {
            var first = Create();
            var second = Create();
            first.Diagnose(2);
            second.Diagnose(3);
            second.Equip(Loadout.Configure(Loadout.Configure(Loadout.Initial, 1, 4), 4, 3));
            first.Outfit = 1543;
            second.Outfit = 721;
            using var host = new RoomSession(first, 17986);
            using var guest = new RoomSession(second, 17986);
            host.Open(true, false);
            guest.Open(false, false, host.Code);
            yield return Pump(host, guest, () => guest.Ready);
            Assert.AreEqual(80, host.Player(1).Powers.Slots[4].Amount);
            Assert.AreEqual(7, host.Player(1).Powers.Slots[1].Def.Range);
            Assert.AreEqual(721,host.Player(1).Outfit);
            Assert.AreEqual(1543,guest.Player(0).Outfit);
            foreach (string key in new[] { "D2", "Mouse1" })
            {
                second.Keyboard.Press(key, second.Bindings);
                second.Keyboard.Release(key);
            }
            yield return Pump(host, guest, () => second.Powers.Hands[0].Serial == 1);
            Assert.AreEqual(993, second.Body.Remaining);
            foreach (string key in new[] { "E", "D2", "Mouse2" })
            {
                second.Keyboard.Press(key, second.Bindings);
                second.Keyboard.Release(key);
            }
            yield return Pump(host, guest, () => second.Powers.Slots[4].Amount == 79);
            second.Keyboard.Press("R", second.Bindings);
            yield return Pump(host, guest, () => second.Powers.Slots[4].Amount == 80);
            Assert.AreEqual(80, host.Player(1).Powers.Slots[4].Amount);
        }

        [UnityTest]
        public IEnumerator SyncRapidOrbAdjustmentsAndToggleZoom()
        {
            var first = Create();
            var second = Create();
            first.Diagnose(2);
            second.Diagnose(3);
            second.Equip(Loadout.Replace(Loadout.Initial, 0, Ability.SoulOrb));
            second.Bindings.ToggleZoom = true;
            using var host = new RoomSession(first, 17985);
            using var guest = new RoomSession(second, 17985);
            host.Open(true, false);
            guest.Open(false, false, host.Code);
            yield return Pump(host, guest, () => guest.Ready);
            void Press(string key)
            {
                second.Keyboard.Press(key, second.Bindings);
                second.Keyboard.Release(key);
            }
            Press("Mouse2");
            Press("Mouse2");
            Press("Mouse1");
            yield return Pump(host, guest, () => second.Powers.Hands[0].Serial == 1);
            Assert.AreEqual(2, second.Powers.OutputStep);
            Assert.AreEqual(992, host.Player(1).Body.Remaining);
            Assert.AreEqual(992, second.Body.Remaining);
            Press("D3");
            Press("Mouse2");
            yield return Pump(host, guest, () => second.Powers.Zoomed);
            Assert.IsTrue(host.Player(1).Powers.Zoomed);
            Assert.AreEqual(0, second.Powers.OutputStep);
            Press("Mouse1");
            Press("Mouse2");
            yield return Pump(host, guest, () => !second.Powers.Zoomed && second.Powers.Selected(1).Amount == 2);
            Assert.AreEqual(985, second.Body.Remaining);
        }

        [UnityTest]
        public IEnumerator SyncLockedLoadoutAndSharedWall()
        {
            var first = Create();
            var second = Create();
            first.Diagnose(2);
            second.Diagnose(3);
            int layout = Loadout.Replace(Loadout.Replace(Loadout.Initial, 2, Ability.Wall), 3, Ability.Scorpion);
            second.Equip(layout);
            using var host = new RoomSession(first, 17984);
            using var guest = new RoomSession(second, 17984);
            host.Open(true, false);
            guest.Open(false, false, host.Code);
            yield return Pump(host, guest, () => guest.Ready);
            Assert.IsFalse(second.Equip(Loadout.Initial));
            Assert.AreEqual(layout, host.Player(1).Powers.Layout);
            foreach (var key in new[] { "D3", "Mouse1", "Mouse2" })
            {
                second.Keyboard.Press(key, second.Bindings);
                second.Keyboard.Release(key);
            }
            yield return Pump(host, guest, () => second.Powers.Slots[2].Active && second.Powers.Hands[1].Wide);
            Assert.AreEqual(987, second.Body.Remaining);
            Assert.AreEqual(1, host.Player(1).Powers.Hands[0].Serial);
            Assert.AreEqual(Course.Solids.Length+1, first.Player.Solids.Length);
            Assert.AreEqual(first.Player.Solids.Length, second.Player.Solids.Length);
            guest.Stop();
            yield return Pump(host, guest, () => host.Count == 1);
            Assert.AreEqual(Course.Solids.Length, first.Player.Solids.Length);
            Assert.IsTrue(second.Equip(Loadout.Initial));
        }

        [UnityTest]
        public IEnumerator MatchStateReplicatesAndResetsForRematch()
        {
            var first = Create();
            var second = Create();
            first.Diagnose(2);
            second.Diagnose(3);
            using var host = new RoomSession(first, 17987);
            using var guest = new RoomSession(second, 17987);
            host.Open(true, false);
            host.StartMatch();
            Assert.IsNull(host.Match);
            guest.Open(false, false, host.Code);
            yield return Pump(host, guest, () => guest.Ready);
            guest.StartMatch();
            Assert.IsNull(guest.Match);
            host.StartMatch();
            yield return Pump(host, guest, () => second.Match != null);
            Assert.AreEqual(host.Match.Seed, guest.Match.Seed);
            Assert.AreEqual(host.Match.Team(1), guest.Match.Team(1));
            Assert.Less((second.Player.Position - host.Player(1).Player.Position).Length, .01);
            host.Match.Break(1);
            host.Match.Break(District.Panels.Length - 1);
            host.Match.Contact(first, host.Player(1), 10, Module.Sensor);
            yield return Pump(host, guest, () => guest.Match.Removed(1) && guest.Match.Removed(District.Panels.Length - 1));
            Assert.AreEqual(host.Player(1).Body.Remaining, second.Body.Remaining);
            Assert.AreEqual(first.Player.Solids.Length, second.Player.Solids.Length);
            Assert.Zero(second.Impact);
            host.Match.Contact(host.Player(1),first,4,Module.Drive);
            yield return Pump(host,guest,() => (second.Impact & 7) == (byte)ImpactKind.Body);
            byte mark = second.Impact;
            host.Match.Contact(host.Player(1),first,4,Module.Drive);
            yield return Pump(host,guest,() => second.Impact != mark);
            Assert.Zero(second.Powers.Notice);
            int remaining = second.Body.Remaining;
            guest.Restart();
            Assert.AreEqual(remaining, second.Body.Remaining);
            host.Match.Contact(first, host.Player(1), 500, Module.Drive);
            yield return Pump(host, guest, () => guest.Match.Finished);
            Assert.AreEqual(3, guest.Match.Score(0));
            Assert.AreEqual(0, guest.Match.Score(1));
            Assert.IsNull(second.Match);
            Assert.AreEqual(second.Profile.Maximum, second.Body.Remaining);
            host.ReturnToCourse();
            yield return Pump(host, guest, () => guest.Match == null);
            host.StartMatch();
            yield return Pump(host, guest, () => guest.Match != null);
            Assert.IsTrue(System.Array.TrueForAll(guest.Match.Broken, word => word == 0));
            guest.Stop();
            yield return Pump(host, guest, () => host.Match.Finished);
            Assert.AreEqual(2, host.Match.Score(0));
            Assert.AreEqual(0, host.Match.Kills[0]);
        }

        [UnityTest]
        public IEnumerator GuestReceivesConfirmedHitPositionAndClearsItOnMiss()
        {
            var first = Create();
            var second = Create();
            first.Diagnose(2);
            second.Diagnose(3);
            using var host = new RoomSession(first,17991);
            using var guest = new RoomSession(second,17991);
            host.Open(true,false);
            guest.Open(false,false,host.Code);
            yield return Pump(host,guest,() => guest.Ready);
            host.StartMatch();
            yield return Pump(host,guest,() => second.Match != null);
            first.Player.ApplyPose(new V(0,0,2),default,0,true,false,false);
            var shooter = host.Player(guest.Self);
            shooter.Player.ApplyPose(new V(-.62,0,-6),default,0,true,false,false);
            second.Player.Aim(0,.075);
            second.Keyboard.Press("Mouse2",second.Bindings);
            second.Keyboard.Release("Mouse2");
            var hand = second.Powers.Hands[1];
            yield return Pump(host,guest,() => hand.Serial != 0);
            Assert.AreEqual(ImpactKind.Body,hand.Hit);
            Assert.Less((hand.HitPoint-shooter.Powers.Hands[1].HitPoint).Length,.01);
            Assert.AreEqual(ImpactKind.None,second.Powers.Hands[0].Hit);
            yield return Pump(host,guest,() => shooter.Powers.Selected(1).Wait <= 0);
            second.Player.Aim(0,-.65);
            second.Keyboard.Press("Mouse2",second.Bindings);
            second.Keyboard.Release("Mouse2");
            yield return Pump(host,guest,() => hand.Serial == 2);
            Assert.AreEqual(ImpactKind.None,hand.Hit);
            Assert.Zero(hand.HitPoint.Length);
        }

        [Test]
        public void CourseRaceStartsOnMovementAndAllCpuFinish()
        {
            var runner = Create();
            runner.Diagnose(2);
            using var room = new RoomSession(runner);
            room.Race();
            room.Update(.1);
            Assert.AreEqual(11,room.CpuCount);
            Assert.Zero(room.Player(1).Time);
            runner.Keyboard.Press("W",runner.Bindings);
            for (int step=0;step<130;step++) room.Update(.1);
            for (int i=1;i<12;i++)
            {
                var cpu = room.Player(i);
                Assert.IsTrue(cpu.Complete,$"CPU {i} stage {cpu.Stage} z={cpu.Player.Position.Z}");
            }
            room.Restart();
            Assert.Zero(room.Player(1).Time);
            room.Stop();
            Assert.AreEqual(1,runner.Field.Length);
        }

        [UnityTest]
        public IEnumerator CustomFillsOnlyEmptySeatsAndReleasesThemOnReturn()
        {
            var first = Create();
            var second = Create();
            first.Diagnose(2);
            second.Diagnose(3);
            using var host = new RoomSession(first,17996);
            using var guest = new RoomSession(second,17996);
            host.Open(true,false);
            guest.Open(false,false,host.Code);
            yield return Pump(host,guest,() => guest.Ready);
            host.StartMatch(true);
            yield return Pump(host,guest,() => guest.Match!=null);
            Assert.AreEqual(10,guest.CpuCount);
            Assert.AreEqual(2,host.Connected);
            Assert.AreEqual(4095,guest.Match.Participants);
            Assert.IsFalse(guest.HasTeammate);
            second.Order = 2;
            yield return Pump(host,guest,() => host.Player(1).Order==2);
            for (int i=1;i<12;i++)
                if (host.Match.Team(i)!=host.Match.Team(0)) host.Player(i).Body.Spend(host.Player(i).Body.Remaining);
            yield return Pump(host,guest,() => guest.Match.Finished);
            host.ReturnToCourse();
            yield return Pump(host,guest,() => guest.Match==null);
            Assert.AreEqual(2,guest.Count);
            Assert.Zero(guest.CpuCount);
            Assert.Zero(second.Order);
            host.StartMatch();
            yield return Pump(host,guest,() => guest.Match!=null);
            Assert.AreEqual(3,guest.Match.Participants);
        }

        [Test]
        public void CompleteRosterFitsOnePacket()
        {
            var game = Create();
            game.Diagnose(2);
            var match = new CityMatch(44, 4095);
            var bytes = new DataStreamWriter(1200, Allocator.Temp);
            bytes.WriteUInt(1);
            bytes.WriteByte(3);
            bytes.WriteByte(1);
            bytes.WriteByte(12);
            bytes.WriteByte(game.Impact);
            RoomWire.WriteMatch(ref bytes, match);
            for (int i = 0; i < 12; i++) RoomWire.WritePose(ref bytes, i, game);
            RoomWire.WriteHits(ref bytes,game.Powers);
            Assert.IsFalse(bytes.HasFailedWrites);
            Assert.AreEqual(RoomWire.HeaderBytes + 12 * RoomWire.PoseBytes, bytes.Length);
        }

        [UnityTest]
        public IEnumerator RejectWrongCodeThenJoinMoveAndLeave()
        {
            var first = Create();
            var second = Create();
            first.Diagnose(2);
            second.Diagnose(84);
            using var host = new RoomSession(first, 17983);
            using var guest = new RoomSession(second, 17983);
            host.Open(true, false);
            Assert.IsTrue(host.Ready, host.Status);
            guest.Open(false, false, host.Code == "888888" ? "777777" : "888888");
            yield return Pump(host, guest, () => !guest.Active);
            Assert.AreEqual(1, host.Count);
            StringAssert.Contains("コード", guest.Status);
            guest.Open(false, false, host.Code);
            yield return Pump(host, guest, () => guest.Ready);
            guest.Open(true, false);
            Assert.IsFalse(guest.Host);
            Assert.AreEqual(2, host.Count);
            Assert.AreEqual(2, guest.Count);
            Assert.AreEqual(1, guest.Self);
            Assert.AreEqual(Passive.Map, guest.Player(0).Profile.Ability);
            Assert.AreEqual(Passive.Awareness, host.Player(1).Profile.Ability);
            Assert.Greater(host.Player(1).Body.SpeedFactor, first.Body.SpeedFactor);
            host.Player(1).Body.Damage(Module.Drive, 40);
            yield return Pump(host, guest, () => second.Body.Integrity(Module.Drive) == 0);
            Assert.AreEqual(host.Player(1).Body.Remaining, second.Body.Remaining);
            Assert.AreNotEqual(first.Player.Position.X, second.Player.Position.X);
            second.Keyboard.Press("W", second.Bindings);
            second.Keyboard.Press("LeftCtrl", second.Bindings);
            second.Player.Look(750, 0, 10);
            first.Keyboard.Press("D", first.Bindings);
            yield return Pump(host, guest, () => second.Player.Position.X > -.75 && guest.Player(0).Player.Position.X > .2);
            Assert.IsTrue(host.Player(1).Player.Low);
            Assert.That(host.Player(1).Player.Yaw, Is.EqualTo(System.Math.PI / 2).Within(.001));
            Assert.Greater(guest.SentBytes, 0);
            guest.Restart();
            yield return Pump(host, guest, () => second.Player.Position.X < -1.2);
            guest.Stop();
            yield return Pump(host, guest, () => host.Count == 1);
            Assert.IsNull(host.Player(1));
            guest.Open(false, false, host.Code);
            yield return Pump(host, guest, () => guest.Ready);
            Assert.AreEqual(84, host.Player(1).Profile.Code);
            host.Stop();
            yield return Pump(host, guest, () => !guest.Active);
            Assert.IsTrue(second.Paused);
        }
    }
}
