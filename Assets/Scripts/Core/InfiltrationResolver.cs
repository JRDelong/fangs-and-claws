// Assets/Scripts/Core/InfiltrationResolver.cs
using System;

namespace PortalMonster.Core
{
    public enum ObserverKind
    {
        Civilian,
        PatrolOfficer,
        CctvCamera,
        ThermalOrBiometricSensor
    }

    public class ObserverProfile
    {
        public ObserverKind Kind { get; set; }
        public int TargetNumber { get; set; } = 10;
        public bool BypassesMundaneCover { get; set; }
        public int CoverTierPenalty { get; set; }
    }

    public class InfiltrationCheckResult
    {
        public bool Passed { get; set; }
        public int TotalScore { get; set; }
        public bool GrantedEdge { get; set; }
        public bool CoverBroken { get; set; }
        public HostileAwareness ResultingAwareness { get; set; }
        public CoverEvaluation Cover { get; set; } = new();
    }

    public static class InfiltrationResolver
    {
        public static CoverEvaluation EvaluateObserverCover(
            CreatedMonster monster,
            MonsterFamilyDef family,
            SizeCategory currentSize,
            ObserverProfile observer,
            bool inPopulatedHumanZone,
            bool coverBrokenThisScene,
            int threatCoverPenalty = 0)
        {
            bool effectiveBroken = coverBrokenThisScene || observer.BypassesMundaneCover;
            CoverEvaluation cover = MundaneCoverResolver.Evaluate(
                monster, family, currentSize, inPopulatedHumanZone, effectiveBroken, threatCoverPenalty);

            if (!effectiveBroken && observer.CoverTierPenalty > 0)
            {
                int adjustedTier = Math.Clamp(cover.EffectiveTier - observer.CoverTierPenalty, 0, 3);
                cover.EffectiveTier = adjustedTier;
                cover.SkillBonus = adjustedTier;
                cover.GrantsEdge = adjustedTier >= 3;
                cover.InitialAwareness = adjustedTier switch
                {
                    >= 2 => HostileAwareness.Overlooked,
                    1 => HostileAwareness.Curious,
                    _ => HostileAwareness.Alerted
                };
            }

            return cover;
        }

        public static ObserverProfile CreateDefaultObserver(ObserverKind kind) => kind switch
        {
            ObserverKind.Civilian => new ObserverProfile
            {
                Kind = ObserverKind.Civilian,
                TargetNumber = 9,
                BypassesMundaneCover = false,
                CoverTierPenalty = 0
            },
            ObserverKind.PatrolOfficer => new ObserverProfile
            {
                Kind = ObserverKind.PatrolOfficer,
                TargetNumber = 11,
                BypassesMundaneCover = false,
                CoverTierPenalty = 0
            },
            ObserverKind.CctvCamera => new ObserverProfile
            {
                Kind = ObserverKind.CctvCamera,
                TargetNumber = 11,
                BypassesMundaneCover = false,
                CoverTierPenalty = 1
            },
            ObserverKind.ThermalOrBiometricSensor => new ObserverProfile
            {
                Kind = ObserverKind.ThermalOrBiometricSensor,
                TargetNumber = 13,
                BypassesMundaneCover = true,
                CoverTierPenalty = 0
            },
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        public static InfiltrationCheckResult ResolveObserverCheck(
            CreatedMonster monster,
            MonsterFamilyDef family,
            SizeCategory currentSize,
            string skillUsed,
            int dieRoll,
            ObserverProfile observer,
            bool inPopulatedHumanZone,
            bool coverBrokenThisScene,
            int threatCoverPenalty = 0)
        {
            CoverEvaluation cover = EvaluateObserverCover(
                monster, family, currentSize, observer, inPopulatedHumanZone, coverBrokenThisScene, threatCoverPenalty);

            bool skillEligible = family.MundaneCover.CoveredSkills
                .Exists(s => string.Equals(s, skillUsed, StringComparison.OrdinalIgnoreCase));

            int skillRank = monster.Skills.TryGetValue(skillUsed, out int rank) ? rank : 0;
            int governingAttr = string.Equals(skillUsed, "Guile", StringComparison.OrdinalIgnoreCase)
                ? monster.FinalAttributes.DOM
                : string.Equals(skillUsed, "Scouting", StringComparison.OrdinalIgnoreCase)
                    ? monster.FinalAttributes.INS
                    : monster.FinalAttributes.AGI;

            int coverBonus = skillEligible ? cover.SkillBonus : 0;
            bool grantsEdge = skillEligible && cover.GrantsEdge;
            int total = dieRoll + governingAttr + skillRank + coverBonus;
            bool passed = total >= observer.TargetNumber;

            HostileAwareness awareness = passed
                ? cover.InitialAwareness
                : (cover.EffectiveTier >= 2 && !observer.BypassesMundaneCover
                    ? HostileAwareness.Curious
                    : HostileAwareness.Alerted);

            return new InfiltrationCheckResult
            {
                Passed = passed,
                TotalScore = total,
                GrantedEdge = grantsEdge,
                CoverBroken = awareness == HostileAwareness.Alerted,
                ResultingAwareness = awareness,
                Cover = cover
            };
        }
    }
}

