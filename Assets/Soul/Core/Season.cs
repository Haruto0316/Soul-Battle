using System;
using System.Collections.Generic;
using System.Linq;

namespace Soul
{
    [Serializable]
    public sealed class SeasonRules
    {
        public string[] names;
        public int promotion, afterDrop, winBase, lossBase, minDelta, maxDelta, penalty, certification, spread, suspensionSeconds;
        public bool Valid()
        {
            return names != null && names.Length == 7 && promotion > 0 && afterDrop > 0 && afterDrop < promotion &&
                winBase > 0 && lossBase > 0 && minDelta > 0 && minDelta <= maxDelta && maxDelta <= promotion &&
                suspensionSeconds >= 0 && penalty > 0 && penalty <= maxDelta && certification > 0 && spread >= 0 && spread <= 20;
        }

        public string Label(int tier) { return names[tier/3] + (tier%3+1); }
    }

    [Serializable]
    public sealed class Standing
    {
        public int tier, rp, played, top, adjustment;
        public bool protectedZero;

        // Tied teams share their rank and are never used to compute a margin.
        public int Record(int[] points, int side, SeasonRules rules)
        {
            int own = points[side], ahead = 0, above = int.MaxValue, below = int.MaxValue;
            foreach (int p in points)
            {
                if (p > own) { ahead++; above = Math.Min(above, p-own); }
                if (p < own) below = Math.Min(below, own-p);
            }
            if (ahead < 2)
            {
                top++;
                if (below != int.MaxValue) adjustment += below;
            }
            else if (above != int.MaxValue) adjustment -= above;
            if (++played < 3) return 0;
            int sign = top >= 2 ? 1 : -1;
            int amount = sign > 0 ? rules.winBase : rules.lossBase;
            int delta = sign*Math.Max(rules.minDelta, Math.Min(rules.maxDelta,amount+sign*adjustment));
            played = top = adjustment = 0;
            Apply(delta,rules);
            return delta;
        }

        public void Apply(int delta, SeasonRules rules)
        {
            if (delta < 0 && rp == 0 && protectedZero && tier > 0)
            {
                tier--;
                rp = rules.afterDrop;
            }
            else
            {
                rp = Math.Max(0,rp+delta);
                if (tier < 20 && rp >= rules.promotion) { rp -= rules.promotion; tier++; }
            }
            protectedZero = delta < 0 && rp == 0;
        }
    }

    [Serializable]
    public sealed class Played
    {
        public string round;
        public int rank, points, delta, clan;
        public bool left, cpu;
    }

    [Serializable]
    public sealed class Account
    {
        public string identity, name, controls;
        public int id, layout, clan, invitation, wins, exits;
        public int outfit;
        public bool tutorialDone;
        public long suspendedUntil;
        public Standing standing = new Standing();
        public List<Played> history = new List<Played>();
    }

    [Serializable]
    public sealed class Clan
    {
        public int id, leader, games, total;
        public string name;
        public double Rating { get { return games == 0 ? 0 : (double)total/games; } }
    }

    [Serializable]
    public sealed class Season
    {
        public List<Account> accounts = new List<Account>();
        public List<Clan> clans = new List<Clan>();
        public int nextClan = 1;

        public Account Login(string identity, int layout, string controls, int outfit = 0, bool tutorialDone = false)
        {
            var found = accounts.Find(a => a.identity == identity);
            if (found != null)
            {
                found.tutorialDone |= tutorialDone;
                return found;
            }
            int id = 1001 + accounts.Count;
            var account = new Account { identity = identity, name = "SOUL" + id, id = id,
                layout = layout, controls = controls, outfit = outfit, tutorialDone = tutorialDone };
            accounts.Add(account);
            return account;
        }

        public IEnumerable<Account> Members(int id) { return accounts.Where(a => id != 0 && a.clan == id); }
        public IEnumerable<Account> Elite()
        {
            return accounts.Where(a => a.standing.tier == 20).OrderByDescending(a => a.standing.rp).ThenBy(a => a.id);
        }
        public IEnumerable<Clan> Board(SeasonRules rules)
        {
            return clans.Where(c => c.games >= rules.certification).OrderByDescending(c => c.Rating).ThenBy(c => c.id);
        }

        public bool Create(Account owner, string name)
        {
            if (owner.clan != 0 || clans.Exists(c => string.Equals(c.name,name,StringComparison.OrdinalIgnoreCase))) return false;
            owner.clan = nextClan++;
            owner.invitation = 0;
            clans.Add(new Clan { name=name, leader=owner.id, id=owner.clan });
            return true;
        }

        public bool Invite(Account owner, int id)
        {
            var member = accounts.Find(a => a.id == id);
            if (member == null || member.clan != 0 || !clans.Exists(c => c.id == owner.clan && c.leader == owner.id) ||
                Members(owner.clan).Count() >= 5) return false;
            member.invitation = owner.clan;
            return true;
        }

        public bool Join(Account user)
        {
            if (user.clan != 0 || !clans.Exists(c => c.id == user.invitation) ||
                Members(user.invitation).Count() >= 5) return false;
            user.clan = user.invitation;
            user.invitation = 0;
            return true;
        }

        public bool Leave(Account user)
        {
            var clan = clans.Find(c => c.id == user.clan);
            if (clan == null) return false;
            user.clan = 0;
            if (user.id != clan.leader) return true;
            var next = Members(clan.id).FirstOrDefault();
            if (next != null) clan.leader = next.id;
            else
            {
                clans.Remove(clan);
                foreach (var a in accounts) if (a.invitation == clan.id) a.invitation = 0;
            }
            return true;
        }

        // Four groups of three. Return two bits per seat or -1 when the lobby is not eligible.
        public static int Teams(Account[] seats, bool clan, SeasonRules rules)
        {
            if (seats.Length != 12 || seats.Any(a => a == null) || seats.Select(a => a.id).Distinct().Count() != 12) return -1;
            int mask = 0;
            if (clan)
            {
                var groups = seats.Select(a => a.clan).Distinct().ToList();
                if (groups.Count != 4 || groups.Contains(0) || groups.Any(g => seats.Count(a => a.clan == g) != 3)) return -1;
                for (int i = 0; i < seats.Length; i++) mask |= groups.IndexOf(seats[i].clan) << (2*i);
            }
            else
            {
                if (seats.Max(a => a.standing.tier)-seats.Min(a => a.standing.tier) > rules.spread) return -1;
                var order = Enumerable.Range(0,12).OrderByDescending(i => seats[i].standing.tier)
                    .ThenByDescending(i => seats[i].standing.rp).ToArray();
                for (int i = 0; i < 12; i++)
                    mask |= (i/4 == 1 ? 3-i%4 : i%4) << (2*order[i]);
            }
            return mask;
        }

        // Fill a temporary copy only. Synthetic clan ids never enter the database.
        public static int TeamsWithCpu(Account[] seats, bool clan, SeasonRules rules)
        {
            if (seats.Length!=12) return -1;
            var copy = (Account[])seats.Clone();
            var people = seats.Where(a => a!=null).ToArray();
            if (people.Length==0) return -1;
            var groups = people.Select(a => a.clan).Distinct().ToList();
            if (clan && (groups.Count>4 || groups.Contains(0) ||
                groups.Any(g => people.Count(a => a.clan==g)>3))) return -1;
            while (groups.Count<4) groups.Add(-1-groups.Count);
            for (int i=0; i<copy.Length; i++)
            {
                if (copy[i]!=null) continue;
                var cpu = new Account { id = -1-i, standing = people[i%people.Length].standing };
                if (clan) cpu.clan = groups.First(g => copy.Count(a => a!=null && a.clan==g)<3);
                copy[i] = cpu;
            }
            return Teams(copy,clan,rules);
        }

        // Only the authority settles a frozen round. A retried settlement must not award twice.
        public bool Settle(string round, Account[] seats, CityMatch match, bool clan, int left, SeasonRules rules, bool cpu = false)
        {
            if (!match.Finished || match.Participants != 4095 || string.IsNullOrEmpty(round) ||
                seats.Length!=12 || seats.All(a => a==null) || seats.Any(a => a==null ? !cpu : a.history.Exists(h => h.round == round))) return false;
            int[] points = Enumerable.Range(0,4).Select(match.Score).ToArray();
            var counted = new HashSet<int>();
            for (int i = 0; i < seats.Length; i++)
            {
                var a = seats[i];
                if (a==null) continue;
                int team = match.Team(i);
                var result = new Played { round = round, rank = match.Rank(team), clan = clan ? a.clan : 0,
                    left = (left & (1 << i)) != 0 };
                if (cpu)
                {
                    result.cpu = true;
                    result.points = result.left ? 0 : points[team];
                    a.history.Add(result);
                    continue;
                }
                if (clan && counted.Add(a.clan))
                {
                    var c = clans.Find(x => x.id == a.clan);
                    c.total += points[team];
                    c.games++;
                }
                if (result.left)
                {
                    a.exits++;
                    a.suspendedUntil = DateTime.UtcNow.AddSeconds(rules.suspensionSeconds).Ticks;
                    if (!clan)
                    {
                        result.delta = -rules.penalty;
                        a.standing.Apply(result.delta,rules);
                    }
                }
                else
                {
                    result.points = points[team];
                    if (result.rank == 1) a.wins++;
                    if (!clan) result.delta = a.standing.Record(points,team,rules);
                }
                a.history.Add(result);
            }
            return true;
        }
    }
}
