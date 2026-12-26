using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using static Soul.RoomWire;
using EventType = Unity.Networking.Transport.NetworkEvent.Type;

namespace Soul
{
    // One driver per room. A host simulates each participant using its own copy of the tuning.
    public sealed partial class RoomSession : IDisposable
    {
        [Serializable]
        sealed class NetworkTuning
        {
            public int localPort, sendHz;
            public float localConnectSeconds, relayConnectSeconds, handshakeSeconds, rosterTimeoutSeconds;
            public float inputTimeoutSeconds, reconnectSeconds, resultsSeconds;

            public static NetworkTuning Load()
            {
                var config = JsonUtility.FromJson<NetworkTuning>(Resources.Load<TextAsset>("Network").text);
                if (config.localPort < 1024 || config.localPort > ushort.MaxValue ||
                    config.sendHz < 5 || config.sendHz > 60 || config.localConnectSeconds <= 0 ||
                    config.relayConnectSeconds <= 0 || config.handshakeSeconds <= 0 ||
                    config.rosterTimeoutSeconds <= 0 || config.inputTimeoutSeconds <= 0 ||
                    config.reconnectSeconds <= 0 || config.resultsSeconds <= 0)
                    throw new InvalidOperationException("Invalid room settings in Network.json");
                return config;
            }
        }

        readonly NetworkTuning tuning = NetworkTuning.Load();
        readonly Trial local;
        readonly Guid session = Guid.NewGuid();
        readonly Dictionary<Guid, byte> profiles = new();
        readonly ushort port;
        readonly Dictionary<NetworkConnection, Seat> peers = new();
        readonly Dictionary<NetworkConnection, double> pending = new();
        readonly List<NetworkConnection> expired = new();
        readonly Trial[] players = new Trial[Capacity];
        NetworkDriver driver;
        NetworkPipeline reliable;
        NetworkConnection server;
        int generation;
        double began, lastRoster, sendAt, accumulator;
        uint sequence, received;
        byte jumps, resets;
        readonly byte[] actions = new byte[7];
        public bool Active { get; private set; }
        public bool Ready { get; private set; }
        public bool Host { get; private set; }
        public bool Relay { get; private set; }
        public int Self { get; private set; }
        public string Code { get; private set; } = "";
        public string Status { get; private set; } = "";
        public int Count { get; private set; }
        public long SentBytes { get; private set; }
        public long ReceivedBytes { get; private set; }
        public double MeanUpdateMs { get; private set; }
        long samples;
        public Trial Player(int id) => players[id];

        public RoomSession(Trial game, ushort? port = null)
        {
            local = game;
            this.port = port ?? (ushort)tuning.localPort;
        }

        public void Open(bool host, bool relay, string code = "", string profile = "course", bool dedicated = false)
        {
            if (Active) return;
            if (local.Profile.Code == 0) { Status = "魂適性診断を完了してください"; return; }
            if (!host && !ValidCode(code)) { Status = "参加コードを確認してください"; return; }
            Dedicated = host && dedicated;
            relayProfile = profile;
            Host = host;
            Relay = relay;
            Active = true;
            Self = host && !Dedicated ? 0 : -1;
            Code = host ? "" : code;
            sequence = received = 0;
            jumps = resets = 0;
            Array.Clear(actions, 0, actions.Length);
            Recoveries = 0;
            SentBytes = ReceivedBytes = 0;
            samples = 0;
            MeanUpdateMs = 0;
            accumulator = 0;
            began = sendAt = Time.realtimeSinceStartupAsDouble;
            Status = host ? "ルームを作成中…" : "接続中…";
            if (relay) _ = OpenRelay(++generation, profile);
            else
            {
                if (host) Code = UnityEngine.Random.Range(100000, 1000000).ToString();
                try { StartDriver(default); }
                catch (Exception) { Stop("ローカル接続を開始できません"); }
            }
        }

        async Task OpenRelay(int attempt, string profile)
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(profile));
                if (generation != attempt) return;
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                if (generation != attempt) return;
                RelayServerData data;
                if (Host)
                {
                    var allocation = await RelayService.Instance.CreateAllocationAsync(Dedicated ? Capacity : Capacity - 1);
                    if (generation != attempt) return;
                    string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                    if (generation != attempt) return;
                    Code = code;
                    data = allocation.ToRelayServerData("dtls");
                }
                else
                {
                    var allocation = await RelayService.Instance.JoinAllocationAsync(Code);
                    if (generation != attempt) return;
                    data = allocation.ToRelayServerData("dtls");
                }
                StartDriver(data);
            }
            catch (Exception e)
            {
                if (attempt != generation) return;
                string reason = e is RequestFailedException error ? error.ErrorCode.ToString() : e.GetType().Name;
                if (Reconnecting) ConnectionLost(Time.realtimeSinceStartupAsDouble);
                else Stop("Relay 接続失敗  /  " + reason);
            }
        }

        void StartDriver(RelayServerData data)
        {
            var settings = new NetworkSettings(Allocator.Temp);
            if (Relay) settings.WithRelayParameters(ref data);
            try { driver = NetworkDriver.Create(settings); }
            finally { settings.Dispose(); }
            reliable = driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
            if (Host)
            {
                var endpoint = Relay ? NetworkEndpoint.AnyIpv4 : NetworkEndpoint.LoopbackIpv4.WithPort(port);
                if (driver.Bind(endpoint) != 0 || driver.Listen() != 0)
                {
                    Stop("ルームを開けません。同じPCのホストを確認してください");
                    return;
                }
                if (!Relay) Enter();
            }
            else server = driver.Connect(Relay ? data.Endpoint : NetworkEndpoint.LoopbackIpv4.WithPort(port));
        }

        void Enter()
        {
            Ready = true;
            Status = "接続済み";
            if (Dedicated && Host) return;
            local.Reset();
            players[Self] = local;
            local.JoinField(players);
            Count = 1;
        }

        public void Stop(string message = "")
        {
            generation++;
            CloseHostedLeague();
            if (driver.IsCreated)
            {
                if (!Host && server.IsCreated)
                {
                    if (Ready && !Reconnecting && driver.BeginSend(reliable, server, out var leave) == 0)
                    {
                        leave.WriteByte(Leave);
                        Send(ref leave);
                        driver.ScheduleFlushSend().Complete();
                    }
                    driver.Disconnect(server);
                }
                foreach (var pair in peers) driver.Disconnect(pair.Key);
                // Transport processes disconnect requests in its update job before flushing.
                driver.ScheduleUpdate().Complete();
                driver.Dispose();
                driver = default;
            }
            peers.Clear();
            CloseLeague();
            profiles.Clear();
            reserved.Clear();
            identities.Clear();
            Reconnecting = Dedicated = false;
            ResetTeam();
            pending.Clear();
            Array.Clear(players, 0, Capacity);
            match = null;
            Solo = CourseRace = Casual = false;
            if (Ready) { local.JoinField(null); local.SetMatch(null, 0); local.Pause(true); }
            Active = Ready = false;
            Code = "";
            Count = 0;
            Status = message;
        }

        public void Dispose() => Stop();

        public void Restart()
        {
            if (match != null || (Dedicated && Host)) return;
            if (Ready && !Host) resets++;
            local.Reset();
            if (CourseRace)
            {
                accumulator = 0;
                for (int i=1;i<Capacity;i++) players[i].Reset();
            }
        }

        internal void ToggleFill()
        {
            if (Ready && Dedicated && !Host && Count<Capacity && match==null && (!Ranked || Card?.queue>0))
                local.Fill = !local.Fill;
        }

        public void Update(double dt)
        {
            if (!Active) return;
            if (leagueHost != null && !TickHostedLeague(dt)) return;
            if (Solo)
            {
                if (!local.Paused && CourseRace) RaceStep(dt);
                else if (!local.Paused) StepMatch(dt, 0);
                return;
            }
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            Pump(dt);
            if (!Ready) return;
            if (loginDeadline > 0 && Time.realtimeSinceStartupAsDouble >= loginDeadline)
                EndLogin("認証がタイムアウトしました。もう一度ログインしてください");
            if (autoRegister && Ranked)
            {
                autoRegister = false;
                Request(LeagueOp.Login);
            }
            double elapsed = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 /
                System.Diagnostics.Stopwatch.Frequency;
            MeanUpdateMs += (elapsed - MeanUpdateMs) / ++samples;
        }

        void Pump(double dt)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (Reconnecting && now >= retryUntil)
            {
                Stop("再接続の猶予時間を過ぎました");
                return;
            }
            if (Reconnecting && retryAt > 0)
            {
                if (now >= retryAt) RetryTransport(now);
                return;
            }
            if (!Ready && now - began > (Relay ? tuning.relayConnectSeconds : tuning.localConnectSeconds))
            {
                Stop("接続がタイムアウトしました");
                return;
            }
            if (!driver.IsCreated) return;
            driver.ScheduleUpdate().Complete();
            if (Relay)
            {
                var status = driver.GetRelayConnectionStatus();
                if (status == RelayConnectionStatus.AllocationInvalid) { ConnectionLost(now); return; }
                if (Host && !Ready && status == RelayConnectionStatus.Established) Enter();
            }
            if (Host)
            {
                NetworkConnection c;
                while ((c = driver.Accept()).IsCreated)
                {
                    if (pending.Count >= Capacity) driver.Disconnect(c);
                    else pending[c] = now;
                }
                expired.Clear();
                foreach (var pair in pending) if (now - pair.Value > tuning.handshakeSeconds) expired.Add(pair.Key);
                foreach (var old in expired) { driver.Disconnect(old); pending.Remove(old); }
            }
            while (Active)
            {
                var type = driver.PopEvent(out var connection, out var data);
                if (type == EventType.Empty) break;
                if (type == EventType.Disconnect)
                {
                    if (!Host) { ConnectionLost(now); return; }
                    pending.Remove(connection);
                    Release(connection, now, false);
                }
                if (type == EventType.Data)
                {
                    ReceivedBytes += data.Length;
                    if (Host) OnHostData(connection, ref data, now);
                    else OnClientData(ref data, now);
                }
                if (type == EventType.Connect && !Host &&
                    driver.BeginSend(reliable, server, out var hello) == 0)
                {
                    WriteHello(ref hello, Code, session, local.Profile.Code, local.Powers.Layout, match?.Seed ?? 0, local.Outfit, local.TutorialDone);
                    Send(ref hello);
                }
            }
            if (!Ready) return;
            if (Host)
            {
                ExpireSeats(now);
                if (Dedicated && match==null && Count>0 && Count<Capacity && FillVotes==Count)
                    StartMatch(true);
                if (match != null) StepMatch(dt, now);
                else
                {
                    if (!Dedicated)
                    {
                        if (local.Paused) local.Advance(dt, new InputFrame { Cancel = true });
                        else local.Advance(dt);
                    }
                    accumulator += Math.Min(dt, .1);
                    while (accumulator >= Motor.Step)
                    {
                        foreach (var peer in peers.Values) peer.Tick(now, tuning.inputTimeoutSeconds);
                        accumulator -= Motor.Step;
                    }
                }
                if (now >= sendAt)
                {
                    sequence++;
                    foreach (var pair in peers) SendRoster(pair.Key, pair.Value.Id);
                }
            }
            else
            {
                if (now - lastRoster > tuning.rosterTimeoutSeconds) { ConnectionLost(now); return; }
                if (Reconnecting) return;
                var input = local.Paused ? new InputFrame { Cancel = true } : local.Keyboard.Consume(local.Bindings);
                if (input.Jump) jumps++;
                for (int i = 0; i < actions.Length; i++)
                    if (i == 5) actions[i] = unchecked((byte)(actions[i] + input.RightClicks));
                    else if ((input.Actions & (1 << i)) != 0) actions[i]++;
                if (now >= sendAt && driver.BeginSend(server, out var writer) == 0)
                {
                    WriteControl(ref writer, ++sequence, input, local.Player, jumps, resets, (float)local.Aspect, actions, match?.Seed ?? 0, local.Order,local.Fill);
                    Send(ref writer);
                }
            }
            if (now >= sendAt) sendAt = now + 1.0 / tuning.sendHz;
        }

        void Send(ref DataStreamWriter packet)
        {
            int bytes = driver.EndSend(packet);
            if (bytes > 0) SentBytes += bytes;
        }

        void OnHostData(NetworkConnection c, ref DataStreamReader data, double now)
        {
            if (data.Length < 1) return;
            byte kind = data.ReadByte();
            if (peers.TryGetValue(c, out var existing))
            {
                if (kind == LeagueRequest && store != null) HandleLeague(c,existing.Id,ref data,now);
                else if (kind == Leave) Release(c, now, true);
                else if (kind == Control && match?.Finished != true) existing.Receive(ref data, now);
                else ReceiveTeam(kind, existing.Id, ref data, now);
                return;
            }
            if (!pending.ContainsKey(c) || kind != Hello) return;
            if (!Ready || !Accept(ref data, Code, match?.Seed ?? 0, out Guid id, out byte profile, out int layout, out int outfit, out bool taught) ||
                !Admit(c, id, profile, layout, outfit, taught, now))
            {
                if (driver.BeginSend(reliable, c, out var decline) == 0)
                {
                    decline.WriteByte(Refused);
                    Send(ref decline);
                }
                return;
            }
            pending.Remove(c);
        }

        void SendRoster(NetworkConnection c, byte id)
        {
            if (driver.BeginSend(c, out var writer) != 0) return;
            writer.WriteByte(Roster);
            writer.WriteUInt(sequence);
            writer.WriteByte(id);
            writer.WriteByte((byte)(Count | (Dedicated ? 128 : 0) | (Ranked ? 64 : 0)));
            writer.WriteByte(players[id].Impact);
            WriteMatch(ref writer, match);
            for (int i = 0; i < Capacity; i++)
                if (players[i] != null) WritePose(ref writer, i, players[i]);
            WriteHits(ref writer,players[id].Powers);
            Send(ref writer);
        }

        void OnClientData(ref DataStreamReader data, double now)
        {
            if (data.Length == 0) return;
            byte kind = data.ReadByte();
            if (kind == Refused) { Stop("コード相違、満員、試合中のいずれかです"); return; }
            if (kind == LeagueResponse && Ready && Ranked) { ReadLeague(ref data); return; }
            if (kind == Voice && Ready && !Reconnecting) { ReceiveTeam(kind, -1, ref data, now); return; }
            if (kind != Roster || data.Length < HeaderBytes) return;
            uint next = data.ReadUInt();
            int self = data.ReadByte(), count = data.ReadByte();
            bool dedicated = (count & 128) != 0;
            bool ranked = dedicated && (count & 64) != 0;
            count &= 63;
            if (next <= received || count < 1 || count > Capacity || (!dedicated && self == 0) || self >= Capacity ||
                (Ready && self != Self) || data.Length != HeaderBytes + count * PoseBytes) return;
            byte impact = data.ReadByte();
            if ((impact & 7) > (int)ImpactKind.Structure) return;
            if (requireLeague && !ranked)
            {
                Stop("ランク戦のコードを入力してください。カスタム戦はマルチプレイから参加できます");
                return;
            }
            Dedicated = dedicated;
            Ranked = ranked;
            if (!Ready) { Self = self; Enter(); }
            var previous = match;
            if (!ReadMatch(ref data, ref match, self)) { Stop("試合情報が不正です"); return; }
            if (previous != match || local.Match != null && match?.Finished == true) ResetTeam();
            var live = match?.Finished == true ? null : match;
            int seen = 0;
            for (int i = 0; i < count; i++)
            {
                int slot = data.ReadByte();
                if (slot >= Capacity || (seen & (1 << slot)) != 0) { Stop("ルーム情報が不正です"); return; }
                seen |= 1 << slot;
                byte profile = data.ReadByte();
                int layout = data.ReadInt();
                if (!Loadout.Valid(layout) || profile == 0 || profile > Aptitude.Patterns ||
                    (slot == Self && (profile != local.Profile.Code || layout != local.Powers.Layout)))
                {
                    Stop("魂適性または装備が一致しません");
                    return;
                }
                if (players[slot]?.Profile.Code != profile || players[slot].Powers.Layout != layout)
                {
                    players[slot] = new Trial(local.Tune, new Controls(), code: profile);
                    players[slot].Equip(layout);
                    players[slot].JoinField(players);
                }
                if (live != null && live.Team(slot) < 0) { Stop("参加情報が不正です"); return; }
                if (players[slot].Match != live) players[slot].SetMatch(live, slot);
                if (!ReadPose(ref data, players[slot], slot == Self && !Reconnecting)) { Stop("同期データが不正です"); return; }
            }
            if ((!Dedicated && (seen & 1) == 0) || (seen & (1 << Self)) == 0) { Stop("参加情報を確認できません"); return; }
            for (int i = 0; i < Capacity; i++) if ((seen & (1 << i)) == 0) players[i] = null;
            foreach (var player in players) player?.SyncWalls();
            if (Reconnecting)
            {
                Reconnecting = false;
                Recoveries++;
                Status = "再接続しました";
                local.Keyboard.Clear();
            }
            if (!ReadHits(ref data,local.Powers)) { Stop("命中データが不正です"); return; }
            local.ApplyImpact(impact);
            Count = count;
            received = next;
            lastRoster = now;
        }
    }
}
