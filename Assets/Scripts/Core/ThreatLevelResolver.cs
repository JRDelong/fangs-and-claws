using System;
using System.Collections.Generic;
using System.Linq;

namespace PortalMonster.Core
{
    public sealed class ThreatTierDef
    {
        public int Tier { get; set; }
        public string Label { get; set; } = string.Empty;
        public int MinimumScore { get; set; }
        public int? MaximumScore { get; set; }
        public int WorldStage { get; set; }
        public bool ManaAwakened { get; set; }
        public int CoverPenalty { get; set; }
        public List<string> PrimaryResponsePool { get; set; } = new();
        public string TechnologyProfile { get; set; } = string.Empty;
        public List<string> Equipment { get; set; } = new();
    }

    public sealed class ThreatRulesetDef
    {
        public int QuietTurnDecayPercent { get; set; } = 5;
        public int AwakeningFloor { get; set; } = 2000;
        public Dictionary<string, int> PointWeights { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<ThreatTierDef> Tiers { get; set; } = new();
    }

    public sealed class WorldThreatState
    {
        public int ThreatScore { get; set; }
        public int WorldStage { get; set; } = 1;
        public bool ManaAwakened { get; set; }
        public bool ThreatFloorLocked { get; set; }
        public int QuietTurns { get; set; }
    }

    public sealed class ThreatTierResolution
    {
        public ThreatTierDef Tier { get; set; } = new();
        public float Progress01 { get; set; }
        public int PointsToNextTier { get; set; }
    }

    public static class ThreatLevelResolver
    {
        public static ThreatTierResolution Resolve(int rawThreatScore, ThreatRulesetDef rules)
        {
            if (rules.Tiers.Count == 0)
                throw new InvalidOperationException("Threat ruleset has no tiers.");

            int score = Math.Max(0, rawThreatScore);
            List<ThreatTierDef> tiers = rules.Tiers.OrderBy(tier => tier.MinimumScore).ToList();
            ThreatTierDef current = tiers.LastOrDefault(tier => score >= tier.MinimumScore) ?? tiers[0];
            ThreatTierDef? next = tiers.FirstOrDefault(tier => tier.MinimumScore > current.MinimumScore);

            if (next == null)
                return new ThreatTierResolution { Tier = current, Progress01 = 1f, PointsToNextTier = 0 };

            int bandSize = Math.Max(1, next.MinimumScore - current.MinimumScore);
            int pointsIntoBand = Math.Clamp(score - current.MinimumScore, 0, bandSize);
            return new ThreatTierResolution
            {
                Tier = current,
                Progress01 = (float)pointsIntoBand / bandSize,
                PointsToNextTier = Math.Max(0, next.MinimumScore - score)
            };
        }

        public static ThreatTierResolution UpdateState(WorldThreatState state, ThreatRulesetDef rules)
        {
            state.ThreatScore = Math.Max(0, state.ThreatScore);
            ThreatTierResolution resolution = Resolve(state.ThreatScore, rules);
            if (state.ThreatScore >= rules.AwakeningFloor)
                state.ThreatFloorLocked = true;

            if (state.ThreatFloorLocked)
                state.ThreatScore = Math.Max(rules.AwakeningFloor, state.ThreatScore);

            resolution = Resolve(state.ThreatScore, rules);
            state.WorldStage = resolution.Tier.WorldStage;
            state.ManaAwakened = resolution.Tier.ManaAwakened;
            return resolution;
        }

        public static ThreatTierResolution AddPoints(WorldThreatState state, ThreatRulesetDef rules, int points)
        {
            state.ThreatScore = (int)Math.Min(int.MaxValue, (long)Math.Max(0, state.ThreatScore) + Math.Max(0, points));
            state.QuietTurns = 0;
            return UpdateState(state, rules);
        }

        public static ThreatTierResolution AddWeightedEvent(WorldThreatState state, ThreatRulesetDef rules, string eventId)
        {
            if (!rules.PointWeights.TryGetValue(eventId, out int points))
                throw new ArgumentException($"Unknown threat event '{eventId}'.", nameof(eventId));
            return AddPoints(state, rules, points);
        }

        public static ThreatTierResolution ApplyQuietTurn(WorldThreatState state, ThreatRulesetDef rules)
        {
            UpdateState(state, rules);
            state.QuietTurns++;
            if (!state.ThreatFloorLocked && state.WorldStage == 1 && !state.ManaAwakened)
            {
                double decayFactor = 1.0 - Math.Clamp(rules.QuietTurnDecayPercent, 0, 100) / 100.0;
                state.ThreatScore = Math.Max(0, (int)Math.Floor(state.ThreatScore * decayFactor));
            }
            return UpdateState(state, rules);
        }
    }
}
