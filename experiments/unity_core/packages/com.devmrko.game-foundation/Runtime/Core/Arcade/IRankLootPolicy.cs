using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    public readonly struct RankContext
    {
        public int Rank { get; }
        public int TotalRacers { get; }
        public double DistanceBehindLeader { get; }
        public double ProgressFraction { get; }

        public RankContext(int rank, int totalRacers, double distanceBehindLeader, double progressFraction)
        {
            Rank = rank < 1 ? 1 : rank;
            TotalRacers = totalRacers < 1 ? 1 : totalRacers;
            DistanceBehindLeader = distanceBehindLeader < 0.0 ? 0.0 : distanceBehindLeader;
            ProgressFraction = progressFraction < 0.0 ? 0.0 : (progressFraction > 1.0 ? 1.0 : progressFraction);
        }
    }

    /// <summary>
    /// Reusable Strategy for positional (rank-aware) item distribution across arcade racing and party combat games.
    /// Leaders tend toward defensive/disruptive items; trailing players receive stronger comeback/speed items.
    /// </summary>
    public interface IRankLootPolicy
    {
        string RollItem(RankContext context, IReadOnlyList<string> allowedItems, Func<double> nextUnitDouble);
    }

    public sealed class UniformLootPolicy : IRankLootPolicy
    {
        public string RollItem(RankContext context, IReadOnlyList<string> allowedItems, Func<double> nextUnitDouble)
        {
            if (allowedItems == null || allowedItems.Count == 0) return string.Empty;
            var u = ClampUnit(nextUnitDouble != null ? nextUnitDouble() : 0.0);
            var idx = (int)Math.Floor(u * allowedItems.Count);
            if (idx >= allowedItems.Count) idx = allowedItems.Count - 1;
            return allowedItems[idx];
        }

        internal static double ClampUnit(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0) return 0.0;
            return value >= 1.0 ? 0.9999999 : value;
        }
    }

    public sealed class RankWeightedLootPolicy : IRankLootPolicy
    {
        private readonly Dictionary<string, double> _leaderWeights;
        private readonly Dictionary<string, double> _trailingWeights;
        private readonly Dictionary<string, double> _comebackWeights;
        private readonly double _comebackGapThreshold;

        public RankWeightedLootPolicy(
            Dictionary<string, double> leaderWeights,
            Dictionary<string, double> trailingWeights,
            Dictionary<string, double> comebackWeights = null,
            double comebackGapThreshold = 520.0)
        {
            _leaderWeights = leaderWeights ?? new Dictionary<string, double>();
            _trailingWeights = trailingWeights ?? new Dictionary<string, double>();
            _comebackWeights = comebackWeights ?? _trailingWeights;
            _comebackGapThreshold = comebackGapThreshold > 0.0 ? comebackGapThreshold : 520.0;
        }

        public static RankWeightedLootPolicy CreateDefaultRacePolicy()
        {
            return new RankWeightedLootPolicy(
                leaderWeights: new Dictionary<string, double>
                {
                    ["shield"] = 0.40,
                    ["sleep"] = 0.25,
                    ["shrink"] = 0.23,
                    ["boost"] = 0.12,
                    ["barrel"] = 0.25
                },
                trailingWeights: new Dictionary<string, double>
                {
                    ["boost"] = 0.42,
                    ["sleep"] = 0.24,
                    ["shrink"] = 0.22,
                    ["shield"] = 0.12,
                    ["barrel"] = 0.24
                },
                comebackWeights: new Dictionary<string, double>
                {
                    ["boost"] = 0.62,
                    ["sleep"] = 0.18,
                    ["shrink"] = 0.14,
                    ["shield"] = 0.06,
                    ["barrel"] = 0.16
                },
                comebackGapThreshold: 520.0);
        }

        public string RollItem(RankContext context, IReadOnlyList<string> allowedItems, Func<double> nextUnitDouble)
        {
            if (allowedItems == null || allowedItems.Count == 0) return string.Empty;

            Dictionary<string, double> table;
            if (context.Rank <= 1)
            {
                table = _leaderWeights;
            }
            else if (context.DistanceBehindLeader >= _comebackGapThreshold)
            {
                table = _comebackWeights;
            }
            else
            {
                table = _trailingWeights;
            }

            var totalWeight = 0.0;
            for (var i = 0; i < allowedItems.Count; i++)
            {
                if (table.TryGetValue(allowedItems[i], out var w) && w > 0.0)
                {
                    totalWeight += w;
                }
            }

            if (totalWeight <= 0.0)
            {
                return new UniformLootPolicy().RollItem(context, allowedItems, nextUnitDouble);
            }

            var target = UniformLootPolicy.ClampUnit(nextUnitDouble != null ? nextUnitDouble() : 0.0) * totalWeight;
            var acc = 0.0;
            for (var i = 0; i < allowedItems.Count; i++)
            {
                var id = allowedItems[i];
                if (!table.TryGetValue(id, out var w) || w <= 0.0) continue;
                acc += w;
                if (target <= acc) return id;
            }

            return allowedItems[allowedItems.Count - 1];
        }
    }
}
