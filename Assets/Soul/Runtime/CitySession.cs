using System;

namespace Soul
{
    public sealed partial class RoomSession
    {
        CityMatch match;
        public CityMatch Match => match;
        public bool Solo { get; private set; }

        public bool CourseRace { get; private set; }
        public bool Casual { get; private set; }
        public int FillVotes
        {
            get
            {
                int n = 0;
                foreach (var t in players) if (t?.Fill==true && !t.Cpu) n++;
                return n;
            }
        }

        public int CpuCount
        {
            get
            {
                int n = 0;
                foreach (var player in players) if (player?.Cpu == true) n++;
                return n;
            }
        }

        // No network identities or reconnect reservations are created for CPU seats.
        void Populate(int total)
        {
            for (int i=0;i<total;i++)
            {
                if (players[i]!=null) continue;
                double lane = (i%2==0 ? 1 : -1)*((i+1)/2)*.49;
                V start = CourseRace ? new V(lane,0,-(i/4)*1.2) : default;
                var cpu = new Trial(local.Tune,new Controls(),start,2) { Cpu=true, Outfit=(i*473+59)%Costume.Count };
                players[i] = cpu;
                cpu.JoinField(players);
                Count++;
            }
        }

        public void Race()
        {
            if (Active || local.Profile.Code==0) return;
            Active = Ready = Host = Solo = CourseRace = true;
            Self = 0;
            Count = 1;
            players[0] = local;
            local.Reset();
            Populate(RoomWire.Capacity);
            local.JoinField(players);
            accumulator = 0;
        }

        void RaceStep(double dt)
        {
            local.Advance(dt);
            if (local.Time==0) return;
            accumulator += Math.Min(dt,.1);
            while (accumulator+1e-10>=Motor.Step)
            {
                accumulator -= Motor.Step;
                for (int i=1;i<players.Length;i++)
                {
                    var cpu = players[i];
                    double z = cpu.Player.Position.Z;
                    if (z>38) continue;
                    cpu.Advance(Motor.Step,new InputFrame {
                        Forward=1, Dash=z<6.7 || z>23, Jump=z>6.5 && z<7,
                        Crouch=z>16 && z<23
                    });
                }
            }
        }

        public void PracticeCity(bool full = false, bool casual = false)
        {
            if (Active || local.Profile.Code == 0) return;
            Active = Ready = Host = Solo = true;
            Relay = false;
            Count = 1;
            Self = 0;
            Casual = casual;
            players[0] = local;
            Populate(full || casual ? RoomWire.Capacity : 4);
            local.JoinField(players);
            StartMatch();
        }

        public void StartMatch(bool fill = false)
        {
            if (!Ready || !Host || Count < (fill ? 1 : 2) || match != null || CourseRace) return;
            int plan = -1;
            if (Dedicated && fill && (Count==RoomWire.Capacity || Count!=FillVotes)) return;
            if (Ranked && !PrepareLeague(out plan,fill)) return;
            if (fill) Populate(RoomWire.Capacity);
            int participants = 0;
            for (int i = 0; i < players.Length; i++)
                if (players[i] != null) participants |= 1 << i;
            BeginRound(UnityEngine.Random.Range(1, int.MaxValue),participants,plan);
        }

        internal void RetryPractice()
        {
            if (!Solo || Casual || match?.Finished!=true) return;
            BeginRound(match.Seed,match.Participants,match.Plan);
        }

        void BeginRound(int seed, int participants, int plan)
        {
            ResetTeam();
            match = new CityMatch(seed,participants,plan);
            accumulator = 0;
            for (int i = 0; i < players.Length; i++) players[i]?.SetMatch(match, i);
            foreach (var seat in peers.Values) seat.ClearInput();
        }

        public void ReturnToCourse()
        {
            if (match == null || !Host || !match.Finished) return;
            if (Solo) { Stop(); local.Pause(false); return; }
            ExpireSeats(double.PositiveInfinity);
            for (int i=0;i<players.Length;i++)
                if (players[i]?.Cpu==true) { players[i]=null; Count--; }
            ClearRound();
            match = null;
            accumulator = 0;
            local.Pause(false);
        }

        void StepMatch(double dt, double now)
        {
            if (match.Finished) return;
            accumulator += Math.Min(dt, 1);
            while (accumulator + 1e-10 >= Motor.Step && !match.Finished)
            {
                accumulator -= Motor.Step;
                if (!Dedicated)
                {
                    if (local.Paused) local.Advance(Motor.Step, new InputFrame { Cancel = true });
                    else local.Advance(Motor.Step);
                }
                foreach (var saved in reserved.Values)
                    saved.Seat.Game.Advance(Motor.Step, new InputFrame { Cancel = true });
                foreach (var seat in peers.Values) seat.Tick(now,tuning.inputTimeoutSeconds);
                foreach (var t in players) if (t?.Cpu==true) match.PracticeStep(t);
                match.Tick(players);
                if (!match.Finished) continue;
                if (Ranked) SaveResult();
                // The score and survivor mask remain frozen while the lobby bodies are restored.
                foreach (var seat in peers.Values) seat.ClearInput();
                foreach (var player in players)
                {
                    if (player == null) continue;
                    var impact = player.Impact;
                    player.SetMatch(null, player.Seat);
                    player.ApplyImpact(impact);
                }
                ResetTeam();
                local.Pause(true);
            }
        }
    }
}
