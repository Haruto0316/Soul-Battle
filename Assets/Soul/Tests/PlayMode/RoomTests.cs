using System.Collections;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.TestTools;

namespace Soul.Tests
{
    public class RoomTests
    {
        static Trial Create() => new Trial(new Tuning(Resources.Load<TextAsset>("Movement").text), new Controls());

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
            var seat = new RoomWire.Seat(1, source.Tune, 0);
            void Input(uint number, int forward, double arrival)
            {
                var bytes = new DataStreamWriter(18, Allocator.Temp);
                RoomWire.WriteControl(ref bytes, number, new InputFrame { Forward = forward }, source.Player, 0, 0);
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
        public IEnumerator RejectWrongCodeThenJoinMoveAndLeave()
        {
            var first = Create();
            var second = Create();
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
            host.Stop();
            yield return Pump(host, guest, () => !guest.Active);
            Assert.IsTrue(second.Paused);
        }
    }
}
