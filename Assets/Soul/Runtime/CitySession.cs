using System;

namespace Soul
{
    public sealed partial class RoomSession
    {
        CityMatch match;
        public CityMatch Match => match;
        public bool Solo { get; private set; }

        public void PracticeCity()
        {
            if (Active || local.Profile.Code == 0) return;
            Active = Ready = Host = Solo = true;
            Relay = false;
            Count = 4;
            Self = 0;
            players[0] = local;
            for (int i = 1; i < Count; i++)
                players[i] = new Trial(local.Tune, new Controls(), code: 2) { Outfit = i*473 };
            for (int i = 0; i < Count; i++) players[i].JoinField(players);
            StartMatch();
        }

        public void StartMatch()
        {
            if (!Ready || !Host || Count < 2 || match != null) return;
            int participants = 0;
            for (int i = 0; i < players.Length; i++)
                if (players[i] != null) participants |= 1 << i;
            int plan = -1;
            if (Ranked && !PrepareLeague(out plan)) return;
            ResetTeam();
            match = new CityMatch(UnityEngine.Random.Range(1, int.MaxValue), participants, plan);
            accumulator = 0;
            for (int i = 0; i < players.Length; i++) players[i]?.SetMatch(match, i);
            foreach (var seat in peers.Values) seat.ClearInput();
        }

        public void ReturnToCourse()
        {
            if (match == null || !Host || !match.Finished) return;
            if (Solo) { Stop(); local.Pause(false); return; }
            ExpireSeats(double.PositiveInfinity);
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
                if (Solo)
                {
                    for (int i = 1; i < Count; i++) match.PracticeStep(players[i]);
                }
                else foreach (var seat in peers.Values) seat.Tick(now, tuning.inputTimeoutSeconds);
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
