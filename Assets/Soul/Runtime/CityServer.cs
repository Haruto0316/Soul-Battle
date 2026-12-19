#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;

namespace Soul
{
    // Headless entry points use the same transport, seat simulation and snapshots as interactive games.
    static class CityServer
    {
        public static bool Launch(CourseGame owner, Tuning tune)
        {
            if (!Application.isBatchMode) return false;
            string[] args = Environment.GetCommandLineArgs();
            int load = Array.IndexOf(args, "-cityLoad");
            bool serve = Array.IndexOf(args, "-cityServer") >= 0;
            if (!serve && load < 0) return false;
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            bool probe = Array.IndexOf(args,"-cityTest") >= 0;
            bool full = Array.IndexOf(args,"-fullMatch") >= 0;
            bool relay = Array.IndexOf(args,"-cityRelay") >= 0;
            bool ranked = !probe && Array.IndexOf(args,"-ranked") >= 0;
            owner.enabled = false;
            if (serve) owner.StartCoroutine(Run(Serve(tune, relay, probe, full, ranked)));
            else if (load+1 < args.Length) owner.StartCoroutine(Run(Load(tune, args[load+1], full)));
            else Application.Quit(1);
            return true;
        }

        // A failed headless job must exit instead of leaving an idle player behind.
        static IEnumerator Run(IEnumerator routine)
        {
            using var lifetime = routine as IDisposable;
            while (true)
            {
                try
                {
                    if (!routine.MoveNext()) yield break;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Application.Quit(1);
                    yield break;
                }
                yield return routine.Current;
            }
        }

        static double Now => Time.realtimeSinceStartupAsDouble;

        static IEnumerator Serve(Tuning tune, bool relay, bool probe, bool full, bool ranked)
        {
            using var host = new RoomSession(new Trial(tune, new Controls(), code: 2));
            if (ranked) host.EnableLeague(System.IO.Path.Combine(Application.persistentDataPath,"League"));
            host.Open(true,relay, profile: "city-server", dedicated: true);
            double until = Now + (full ? 800 : 150);
            double start = 0, finish = 0;
            bool advertised = false;
            int rounds = 0;
            while (host.Active && (!probe || Now < until))
            {
                yield return null;
                host.Update(Time.unscaledDeltaTime);
                if (!host.Ready) continue;
                if (!advertised)
                {
                    Debug.Log("CITY_READY " + host.Code);
                    advertised = true;
                }
                if (host.Match == null)
                {
                    if (host.Connected != RoomWire.Capacity) continue;
                    host.StartMatch();
                    if (host.Match == null) continue;
                    start = Now;
                    finish = 0;
                    Debug.Log("CITY_START seats=12 teams=" + host.Match.Teams);
                    if (probe)
                    {
                        host.Match.Break(District.Panels.Length-1);
                        host.Match.Contact(host.Player(1),host.Player(0),8,Module.Drive);
                    }
                    continue;
                }
                var match = host.Match;
                if (probe && !full && !match.Finished && Now-start > 12)
                {
                    for (int i = 1; i < RoomWire.Capacity; i++)
                        if (match.Team(i) != 0 && host.Player(i) != null)
                            match.Contact(host.Player(0), host.Player(i), 1000, Module.Drive);
                }
                if (!match.Finished) continue;
                if (finish == 0)
                {
                    rounds++;
                    finish = Now;
                    Debug.Log($"CITY_RESULT round={rounds} seconds={finish-start:F2} connected={host.Connected} ticks={match.Remaining} sent={host.SentBytes} received={host.ReceivedBytes} meanMs={host.MeanUpdateMs:F3}");
                }
                if (Now-finish < (probe ? 2 : host.ResultsSeconds)) continue;
                if (probe && rounds == 2)
                {
                    Debug.Log("CITY_SERVER_PASS");
                    Application.Quit(0);
                    yield break;
                }
                host.ReturnToCourse();
            }
            Debug.LogError("CITY_SERVER_FAIL " + host.Status);
            Application.Quit(1);
        }

        static IEnumerator Load(Tuning tune, string code, bool full)
        {
            var clients = new RoomSession[RoomWire.Capacity];
            var users = new Trial[clients.Length];
            int rounds = 0, seed = 0;
            bool interrupted = false;
            int restored = 0, moved = 0;
            var heard = new int[clients.Length];
            var nextFrame = new double[clients.Length];
            var tone = new byte[RoomSession.Frame];
            for (int j = 0; j < tone.Length; j++) tone[j] = TeamAudio.Encode(.6f*Mathf.Sin(j*.25f));
            double until = Now + (full ? 800 : 150);
            try
            {
                for (int i = 0; i < clients.Length; i++)
                {
                    users[i] = new Trial(tune,new Controls(),code:(byte)(2+i));
                    clients[i] = new RoomSession(users[i]);
                    int index = i;
                    clients[i].AudioFrame += (from, samples) =>
                    {
                        if (samples[2] != tone[2]) throw new InvalidOperationException("Audio payload mismatch");
                        heard[index] |= 1 << from;
                    };
                    clients[i].Open(false,false,code);
                }
                while (Now < until)
                {
                    yield return null;
                    int complete = 0, seen = 0;
                    for (int i = 0; i < clients.Length; i++)
                    {
                        var room = clients[i];
                        var user = users[i];
                        room.Update(Time.unscaledDeltaTime);
                        if (!room.Active) throw new InvalidOperationException("Disconnected " + i + " " + room.Status);
                        var m = room.Match;
                        if (m == null) continue;
                        if (!room.Dedicated || m.Teams != 4 || m.Participants != 4095 || !m.Removed(District.Panels.Length-1))
                            throw new InvalidOperationException("Invalid match state");
                        seen |= 1 << room.Self;
                        if (!m.Finished)
                        {
                            if (m.Seed == seed) continue;
                            user.Player.Aim(i + (CityMatch.Duration-m.Remaining)*.005, .05);
                            user.Keyboard.Press("W", user.Bindings);
                            if ((user.Player.Position-m.Spawn(room.Self)).Length > .2) moved |= 1 << room.Self;
                            // Feed synthetic sound directly into the transport, never open a device.
                            if (Now >= nextFrame[i] && !room.Reconnecting)
                            {
                                room.MicrophoneMode = RoomSession.Mic.Push;
                                room.Transmit(tone);
                                nextFrame[i] = Math.Max(nextFrame[i]+.02,Now);
                            }
                            if (room.Self == 0 && m.Remaining < CityMatch.Duration-300)
                            {
                                if (!interrupted)
                                {
                                    if (user.Body.Remaining >= user.Profile.Maximum) throw new InvalidOperationException("Damage missing");
                                    interrupted = true;
                                    room.ConnectionLost(Now);
                                }
                                else if (!room.Reconnecting && user.Body.Remaining < user.Profile.Maximum &&
                                    user.Seat == 0 && user.Profile.Code == 2+i) restored = m.Seed;
                            }
                            continue;
                        }
                        if (m.Seed == seed) continue;
                        if (full ? m.Remaining != 0 || m.Score(0) != 6 : m.Remaining == 0 || m.Score(0) != 15)
                            throw new InvalidOperationException("Result mismatch");
                        int expected = 0;
                        for (int j = 0; j < clients.Length; j++)
                            if (j != room.Self && m.Team(room.Self) == m.Team(j)) expected |= 1 << j;
                        if (heard[i] != expected) throw new InvalidOperationException("Unexpected team audio sources");
                        complete++;
                    }
                    if (complete != clients.Length || seen != 4095) continue;
                    seed = clients[0].Match.Seed;
                    if (restored != seed) throw new InvalidOperationException("Reconnect missing");
                    if (moved != 4095) throw new InvalidOperationException("Missing movement");
                    moved = 0;
                    Array.Clear(heard,0,heard.Length);
                    rounds++;
                    Debug.Log($"CITY_CLIENT_RESULT round={rounds} seats={complete} restored=1 moved=12 speakersPerClient=2");
                    if (rounds == 2)
                    {
                        Debug.Log("CITY_CLIENT_PASS");
                        Application.Quit(0);
                        yield break;
                    }
                    interrupted = false;
                }
                Debug.LogError("CITY_LOAD_TIMEOUT");
                Application.Quit(1);
            }
            finally { foreach (var client in clients) client?.Dispose(); }
        }
    }
}
#endif
