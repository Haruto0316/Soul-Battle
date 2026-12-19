#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;

namespace Soul
{
    // Windows integration check. Never runs in a normal interactive session.
    static class RoomProbe
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!Application.isBatchMode) return;
            string[] args = Environment.GetCommandLineArgs();
            int mode = Array.IndexOf(args, "-roomProbe");
            if (mode < 0 || mode + 2 >= args.Length) return;
            var app = UnityEngine.Object.FindFirstObjectByType<CourseGame>();
            app.StartCoroutine(Run(app, args[mode + 1] == "relay", args[mode + 2]));
        }

        static IEnumerator Run(CourseGame app, bool relay, string code)
        {
            Application.targetFrameRate = 60;
            var network = app.Room;
            var trial = app.Game;
            bool host = code == "host";
            app.BeginCourse(host ? (byte)2 : (byte)84);
            trial.Outfit = host ? 711 : 1712;
            int guestLayout = Loadout.Replace(Loadout.Initial, 0, Ability.Scorpion);
            trial.Equip(host ? Loadout.Initial : Loadout.Configure(Loadout.Configure(guestLayout, 1, 4), 4, 3));
            bool advertised = false, moving = false, verified = false;
            bool full = Array.IndexOf(Environment.GetCommandLineArgs(), "-fullMatch") >= 0;
            double deadline = Time.realtimeSinceStartupAsDouble + (full ? 400 : 85);
            bool synced = false, result = false, interrupted = false;
            double completeAt = 0;
            network.Open(host, relay, code, host ? "probe-host" : "probe-client");
            while (network.Active && Time.realtimeSinceStartupAsDouble < deadline)
            {
                yield return null;
                if (!network.Ready) continue;
                if (host && !advertised)
                {
                    advertised = true;
                    Debug.Log("ROOM_READY " + network.Code);
                }
                if (!moving && network.Count == 2)
                {
                    moving = true;
                    trial.Keyboard.Press(trial.Bindings[Command.Forward], trial.Bindings);
                    trial.Keyboard.Press(trial.Bindings[Command.UseLeft], trial.Bindings);
                }
                if (!verified && moving && network.Count == 2 &&
                    network.Player(0).Profile.Code == 2 && network.Player(1).Profile.Code == 84 &&
                    network.Player(0).Outfit == 711 && network.Player(1).Outfit == 1712 &&
                    network.Player(0).Powers.Slots[0].Active && network.Player(1).Powers.Hands[0].Wide &&
                    network.Player(1).Powers.Slots[1].Def.Range == 7 && network.Player(1).Powers.Slots[4].Amount == 80 &&
                    network.Player(1).Body.Remaining == network.Player(1).Profile.Maximum - 4 &&
                    network.Player(1).Body.SpeedFactor > network.Player(0).Body.SpeedFactor &&
                    network.Player(0).Player.Position.Z > 1 && network.Player(1).Player.Position.Z > 1)
                {
                    verified = true;
                    completeAt = Time.realtimeSinceStartupAsDouble;
                    Debug.Log($"ROOM_SYNC self={network.Self} count={network.Count} sent={network.SentBytes} received={network.ReceivedBytes} meanUpdateMs={network.MeanUpdateMs:F3}");
                }
                double now = Time.realtimeSinceStartupAsDouble;
                if (verified && host && network.Match == null && now - completeAt > 1.5)
                {
                    network.StartMatch();
                    network.Match.Contact(trial,network.Player(1),8,Module.Drive);
                    network.Match.Break(0);
                    network.Match.Break(District.Panels.Length - 1);
                    completeAt = now;
                }
                var match = network.Match;
                if (match == null) continue;
                if (!match.Finished && trial.Match == match && match.Removed(0) && match.Removed(District.Panels.Length - 1) &&
                    (network.Player(0).Player.Position - network.Player(1).Player.Position).Length > 1)
                    synced = true;
                if (!host && synced && !interrupted && !match.Finished)
                {
                    interrupted = true;
                    network.ConnectionLost(now);
                }
                if (host && !full && network.Recoveries == 1 && !match.Finished && network.Player(1) != null &&
                    network.Player(1).Body.Remaining < network.Player(1).Profile.Maximum && now - completeAt > 5)
                    match.Contact(trial, network.Player(1), 1000, Module.Drive);
                if (!result && verified && synced && network.Recoveries == 1 && match.Finished && trial.Match == null &&
                    trial.Body.Remaining == trial.Profile.Maximum &&
                    (full ? match.Remaining == 0 && match.Score(0) == 2 && match.Score(1) == 2 :
                        match.Remaining > 0 && match.Score(0) == 3 && match.Score(1) == 0))
                {
                    Debug.Log($"ROOM_CITY reconnect={network.Recoveries} ticks={match.Remaining} points={match.Score(0)}/{match.Score(1)}");
                    completeAt = now;
                    result = true;
                }
                if (result && (host ? network.Count == 1 : now - completeAt > 1))
                {
                    network.Stop();
                    Debug.Log("ROOM_PASS");
                    Application.Quit(0);
                    yield break;
                }
            }
            Debug.Log("ROOM_FAIL " + network.Status);
            network.Stop();
            Application.Quit(1);
        }
    }
}
#endif
