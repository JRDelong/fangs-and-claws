// Assets/Scripts/Core/MundaneCoverResolver.cs
using System;
using System.Collections.Generic;
using System.Linq;

namespace PortalMonster.Core
{
    public enum HostileAwareness
    {
        Overlooked,     // Treated as background wildlife/clutter
        Curious,        // Watches, films, or calls animal control
        Alerted         // Recognizes hostile monster; engages
    }

    public enum CoverBreakTrigger
    {
        LeavingPopulatedHumanZone,
        Attack,
        EssencePower,
        AlertTriggered
    }

    public sealed class CoverSceneState
    {
        public bool IsBroken { get; private set; }
        public CoverBreakTrigger? BreakTrigger { get; private set; }

        public void BreakCover(CoverBreakTrigger trigger)
        {
            IsBroken = true;
            BreakTrigger ??= trigger;
        }
    }

    public class CoverEvaluation
    {
        public int EffectiveTier { get; set; }
        public int SkillBonus { get; set; }
        public bool GrantsEdge { get; set; }
        public HostileAwareness InitialAwareness { get; set; }
        public string CoverLabel { get; set; } = string.Empty;
    }

    public static class MundaneCoverResolver
    {
        private static readonly HashSet<string> OvertTraitIds = new(StringComparer.OrdinalIgnoreCase)
        {
            "wings", "extra_limbs", "horns", "spellcasting_organ", "terrifying_presence"
        };

        public static CoverEvaluation Evaluate(
            CreatedMonster monster,
            MonsterFamilyDef family,
            SizeCategory currentSize,
            bool inPopulatedHumanZone,
            bool coverBrokenThisScene,
            int threatCoverPenalty = 0)
        {
            if (coverBrokenThisScene || !inPopulatedHumanZone)
            {
                return new CoverEvaluation
                {
                    EffectiveTier = 0,
                    SkillBonus = 0,
                    GrantsEdge = false,
                    InitialAwareness = HostileAwareness.Alerted,
                    CoverLabel = family.MundaneCover.CoverLabel
                };
            }

            int tier = family.MundaneCover.BaseCoverTier;

            // Growing larger than Tiny makes passing as harmless wildlife harder
            int sizePenalty = Math.Max(0, (int)currentSize - (int)SizeCategory.Tiny);
            tier -= sizePenalty;

            // Obvious unnatural mutations erode mundane cover
            int overtTraits = monster.TraitIds.Count(OvertTraitIds.Contains);
            tier -= overtTraits;
            tier -= Math.Max(0, threatCoverPenalty);

            if (string.Equals(monster.FlawId, "monstrous_reputation", StringComparison.OrdinalIgnoreCase))
                tier = 0;

            tier = Math.Clamp(tier, 0, 3);

            return new CoverEvaluation
            {
                EffectiveTier = tier,
                SkillBonus = tier switch
                {
                    3 => 3,
                    2 => 2,
                    1 => 1,
                    _ => 0
                },
                GrantsEdge = tier >= 3,
                InitialAwareness = tier switch
                {
                    >= 2 => HostileAwareness.Overlooked,
                    1 => HostileAwareness.Curious,
                    _ => HostileAwareness.Alerted
                },
                CoverLabel = family.MundaneCover.CoverLabel
            };
        }
    }
}

