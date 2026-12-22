using System;
using System.Collections.Generic;

namespace GameFoundation.Core.HorseRace
{
    /// <summary>
    /// Pari-mutuel win pool in virtual points. All stakes on all horses form one pool; when the race ends
    /// the pool is split among the stakes on the winner, so odds = pool / stakes on that horse.
    /// A house seed spread by the forecast keeps odds meaningful in a small friend room; the house never
    /// takes a cut and its share is not paid to anyone.
    /// </summary>
    public sealed class HorsePredictionPool
    {
        private readonly Dictionary<int, double> _seed = new Dictionary<int, double>();
        private readonly Dictionary<string, Dictionary<int, int>> _stakes = new Dictionary<string, Dictionary<int, int>>();

        public int BudgetPerPlayer { get; }
        public int MinStake { get; }
        public double MinOdds { get; }

        public HorsePredictionPool(IReadOnlyDictionary<int, double> forecast, int houseSeedPoints = 1000, int budgetPerPlayer = 1000, int minStake = 10, double minOdds = 1.2)
        {
            if (forecast == null || forecast.Count < 2) throw new ArgumentException("forecast needs at least two horses", nameof(forecast));
            BudgetPerPlayer = budgetPerPlayer;
            MinStake = minStake;
            MinOdds = minOdds;
            var total = 0.0;
            foreach (var kv in forecast) total += Math.Max(0.01, kv.Value);
            foreach (var kv in forecast) _seed[kv.Key] = houseSeedPoints * Math.Max(0.01, kv.Value) / total;
        }

        public IEnumerable<int> Numbers => _seed.Keys;

        public int SpentBy(string player)
        {
            if (!_stakes.TryGetValue(player, out var byHorse)) return 0;
            var sum = 0;
            foreach (var kv in byHorse) sum += kv.Value;
            return sum;
        }

        public int StakeOf(string player, int number)
        {
            return _stakes.TryGetValue(player, out var byHorse) && byHorse.TryGetValue(number, out var points) ? points : 0;
        }

        /// <summary>Adds points on a horse. Returns an error code, or empty on success.</summary>
        public string Place(string player, int number, int points)
        {
            if (string.IsNullOrEmpty(player)) return "invalid_player";
            if (!_seed.ContainsKey(number)) return "unknown_horse";
            if (points < MinStake || points % MinStake != 0) return "invalid_points";
            if (points > BudgetPerPlayer - SpentBy(player)) return "budget_exceeded";
            if (!_stakes.TryGetValue(player, out var byHorse))
            {
                byHorse = new Dictionary<int, int>();
                _stakes[player] = byHorse;
            }
            byHorse.TryGetValue(number, out var current);
            byHorse[number] = current + points;
            return string.Empty;
        }

        /// <summary>Removes all of a player's stakes (allowed only while predictions are open).</summary>
        public int Cancel(string player)
        {
            var spent = SpentBy(player);
            _stakes.Remove(player);
            return spent;
        }

        public double PoolOn(int number)
        {
            var pool = _seed.TryGetValue(number, out var seed) ? seed : 0.0;
            foreach (var byHorse in _stakes.Values)
            {
                if (byHorse.TryGetValue(number, out var points)) pool += points;
            }
            return pool;
        }

        public double TotalPool()
        {
            var total = 0.0;
            foreach (var number in _seed.Keys) total += PoolOn(number);
            return total;
        }

        /// <summary>Current odds rounded down to 0.1, never below MinOdds.</summary>
        public double OddsOf(int number)
        {
            var on = PoolOn(number);
            if (on <= 0) return 0.0;
            var odds = Math.Floor(TotalPool() / on * 10.0) / 10.0;
            return Math.Max(MinOdds, odds);
        }

        public Dictionary<int, double> AllOdds()
        {
            var odds = new Dictionary<int, double>();
            foreach (var number in _seed.Keys) odds[number] = OddsOf(number);
            return odds;
        }

        /// <summary>Points paid back to each player who staked on the winner: floor(stake × final odds).</summary>
        public Dictionary<string, int> Settle(int winner)
        {
            var odds = OddsOf(winner);
            var payouts = new Dictionary<string, int>();
            foreach (var kv in _stakes)
            {
                if (kv.Value.TryGetValue(winner, out var stake) && stake > 0)
                {
                    payouts[kv.Key] = (int)Math.Floor(stake * odds + 1e-9);
                }
            }
            return payouts;
        }

        public Dictionary<string, object> Snapshot()
        {
            var seed = new Dictionary<string, object>();
            foreach (var kv in _seed) seed[kv.Key.ToString()] = kv.Value;
            var stakes = new Dictionary<string, object>();
            foreach (var kv in _stakes)
            {
                var byHorse = new Dictionary<string, object>();
                foreach (var stake in kv.Value) byHorse[stake.Key.ToString()] = stake.Value;
                stakes[kv.Key] = byHorse;
            }
            return new Dictionary<string, object> { ["house"] = seed, ["stakes"] = stakes };
        }

        public void RestoreStakes(Dictionary<string, object> data)
        {
            _stakes.Clear();
            if (data == null || !(data.TryGetValue("stakes", out var raw) && raw is Dictionary<string, object> stakes)) return;
            foreach (var kv in stakes)
            {
                if (!(kv.Value is Dictionary<string, object> byHorse)) continue;
                foreach (var stake in byHorse)
                {
                    if (!int.TryParse(stake.Key, out var number) || !_seed.ContainsKey(number)) continue;
                    var points = Convert.ToInt32(stake.Value, System.Globalization.CultureInfo.InvariantCulture);
                    if (points <= 0) continue;
                    if (!_stakes.TryGetValue(kv.Key, out var target))
                    {
                        target = new Dictionary<int, int>();
                        _stakes[kv.Key] = target;
                    }
                    target[number] = points;
                }
            }
        }
    }

    /// <summary>
    /// Morning-line forecast: runs the same race many times, each time with freshly drawn conditions
    /// (the real ones stay hidden), and counts wins. Seeds come from the race id, never from the real race seed.
    /// </summary>
    public static class HorseRaceForecaster
    {
        public static Dictionary<int, double> WinShares(RaceCard card, int runs = 200, HorseRaceTuning tuning = null, double conditionSpread = 0.025)
        {
            var wins = new Dictionary<int, int>();
            foreach (var horse in card.Horses) wins[horse.Number] = 0;
            var baseSeed = StableHash(card.RaceId);
            var conditionRng = new DeterministicRandom(baseSeed ^ 0x2545F4914F6CDD1DL);
            for (var i = 0; i < runs; i++)
            {
                var trial = card.Clone();
                trial.Condition.Clear();
                foreach (var horse in trial.Horses) trial.Condition[horse.Number] = (conditionRng.NextDouble() * 2.0 - 1.0) * conditionSpread;
                var sim = new HorseRaceSimulator(trial, baseSeed + i * 7919L, tuning);
                sim.RunToEnd();
                wins[sim.FinishOrder[0]] += 1;
            }
            var shares = new Dictionary<int, double>();
            foreach (var kv in wins) shares[kv.Key] = (kv.Value + 1.0) / (runs + wins.Count);
            return shares;
        }

        /// <summary>FNV-1a, identical on every runtime (string.GetHashCode is randomized per process).</summary>
        public static long StableHash(string text)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                foreach (var ch in text ?? string.Empty)
                {
                    hash ^= ch;
                    hash *= 1099511628211UL;
                }
                return (long)(hash & 0x7FFFFFFFFFFFUL);
            }
        }
    }
}
