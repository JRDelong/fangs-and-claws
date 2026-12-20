// Scripts/Core/CharacterCreationEngine.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace PortalMonster.Core
{
    public class MonsterCreationRequest
    {
        public string Name { get; set; } = string.Empty;
        public string FamilyId { get; set; } = string.Empty;                  // Step 1
        public AttributeBlock BasePredatorArray { get; set; } = new();        // Step 2: 4,3,3,2,2,1
        public bool UsePointBuy { get; set; }
        public string OriginId { get; set; } = string.Empty;                  // Step 4
        public MonsterAttribute? OriginBonusAttribute { get; set; }           // Optional (Ancient Bloodline)
        public List<string> TraitIds { get; set; } = new();                   // Step 5: 3 Traits
        public string FlawId { get; set; } = string.Empty;                    // Step 6: 1 Flaw
        public List<string> TrainedSkillPicks { get; set; } = new();          // Step 7: 5 Skills
        public string CoreAppearance { get; set; } = string.Empty;            // Step 9
        public string LairDescription { get; set; } = string.Empty;           // Step 10
    }

    public class DerivedStatistics
    {
        public int Health { get; set; }
        public int Guard { get; set; }
        public int Fortitude { get; set; }
        public int Resolve { get; set; }
        public int Ward { get; set; }
        public int WoundThreshold { get; set; }
        public int WoundLimit { get; set; }
        public int Essence { get; set; }
        public int Soak { get; set; }
        public int MovementFt { get; set; }
        public int HungerRating { get; set; }
        public int CoreCrisisWoundCount { get; set; }
    }

    public class CreatedMonster
    {
        public string Name { get; set; } = string.Empty;
        public string FamilyId { get; set; } = string.Empty;
        public string OriginId { get; set; } = string.Empty;
        public string ThreatRank { get; set; } = "F";
        public int ThreatBonus { get; set; } = 0;
        public int EvolutionStage { get; set; } = 1;
        public AttributeBlock FinalAttributes { get; set; } = new();
        public Dictionary<string, int> Skills { get; set; } = new();
        public List<string> TraitIds { get; set; } = new();
        public string FlawId { get; set; } = string.Empty;
        public string CoreRank { get; set; } = "F";
        public string CoreAppearance { get; set; } = string.Empty;
        public string LairDescription { get; set; } = string.Empty;
        public string SeedModuleName { get; set; } = string.Empty;
        public int UnusedLairModuleSlots { get; set; } = 2;
        public List<SpellDefinition> Spells { get; set; } = new();
        public DerivedStatistics Stats { get; set; } = new();
    }

    public class CharacterCreationEngine
    {
        public static readonly HashSet<string> ValidSkills = new(StringComparer.OrdinalIgnoreCase)
        {
            "Athletics", "Prowl", "Traverse", "Endure", "Sense",
            "Hunt", "Craft", "Lore", "Intimidation", "Command",
            "Guile", "Arcana", "Scouting"
        };

        private readonly Dictionary<string, MonsterFamilyDef> _families;
        private readonly Dictionary<string, OriginDef> _origins;
        private readonly Dictionary<string, TraitDef> _traits;
        private readonly Dictionary<string, FlawDef> _flaws;
        private readonly Dictionary<ChassisType, int> _chassisBonuses;

        public CharacterCreationEngine(
            IEnumerable<MonsterFamilyDef> families,
            IEnumerable<OriginDef> origins,
            IEnumerable<TraitDef> traits,
            IEnumerable<FlawDef> flaws,
            Dictionary<ChassisType, int>? chassisBonuses = null)
        {
            _families = families.ToDictionary(f => f.FamilyId, StringComparer.OrdinalIgnoreCase);
            _origins = origins.ToDictionary(o => o.OriginId, StringComparer.OrdinalIgnoreCase);
            _traits = traits.ToDictionary(t => t.TraitId, StringComparer.OrdinalIgnoreCase);
            _flaws = flaws.ToDictionary(f => f.FlawId, StringComparer.OrdinalIgnoreCase);
            _chassisBonuses = chassisBonuses ?? new Dictionary<ChassisType, int>
            {
                [ChassisType.Fragile] = 0,
                [ChassisType.Light] = 0,
                [ChassisType.Standard] = 0,
                [ChassisType.Heavy] = 0,
                [ChassisType.Titanic] = 0
            };
        }

        public bool TryCreateMonster(
            MonsterCreationRequest req,
            out CreatedMonster? monster,
            out List<string> errors)
        {
            monster = null;
            errors = new List<string>();

            if (string.IsNullOrWhiteSpace(req.Name))
                errors.Add("Monster name is required.");

            // Step 1: Species
            if (!_families.TryGetValue(req.FamilyId, out var family))
            {
                errors.Add($"Step 1: Unknown species '{req.FamilyId}'.");
                return false;
            }

            // Step 2: Predator Array or point buy (same 15-point budget).
            int[] assigned =
            {
                req.BasePredatorArray.MIG,
                req.BasePredatorArray.AGI,
                req.BasePredatorArray.VIT,
                req.BasePredatorArray.INS,
                req.BasePredatorArray.ESS,
                req.BasePredatorArray.DOM
            };
            if (req.UsePointBuy)
            {
                if (assigned.Any(value => value < 1 || value > 4))
                    errors.Add("Step 2: Point-buy attributes must each be between 1 and 4 before bonuses.");
                if (assigned.Sum() != 15)
                    errors.Add("Step 2: Point-buy attributes must total exactly 15 points.");
            }
            else
            {
                Array.Sort(assigned);
                int[] expected = (int[])MonsterFamilyDef.PredatorArray.Clone();
                Array.Sort(expected);
                if (!assigned.SequenceEqual(expected))
                    errors.Add("Step 2: Base attributes must assign the exact Predator Array (4, 3, 3, 2, 2, 1).");
            }

            // Step 3: Species attribute shifts
            AttributeBlock attrs = req.BasePredatorArray + family.AttributeShifts;

            // Step 4: Origin
            if (!_origins.TryGetValue(req.OriginId, out var origin))
            {
                errors.Add($"Step 4: Unknown origin '{req.OriginId}'.");
            }
            else if (origin.GrantsBonusAttributePoint)
            {
                if (req.OriginBonusAttribute is null)
                {
                    errors.Add($"Step 4: Origin '{origin.DisplayName}' requires picking one bonus attribute.");
                }
                else
                {
                    AddAttribute(attrs, req.OriginBonusAttribute.Value, 1);
                    if (attrs.Get(req.OriginBonusAttribute.Value) > origin.MaxAttributeWithOriginBonus)
                        errors.Add($"Step 4: Origin bonus cannot raise {req.OriginBonusAttribute.Value} above {origin.MaxAttributeWithOriginBonus} at creation.");
                }
            }

            // Step 5: 3 Traits
            if (req.TraitIds.Count != family.StartingTraitCount)
                errors.Add($"Step 5: Must select exactly {family.StartingTraitCount} starting Traits.");

            var selectedTraits = new List<TraitDef>();
            var seenTraits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in req.TraitIds)
            {
                if (!_traits.TryGetValue(id, out var trait))
                {
                    errors.Add($"Step 5: Unknown trait '{id}'.");
                    continue;
                }
                if (!seenTraits.Add(id) && !trait.CanTakeMultipleTimes)
                    errors.Add($"Step 5: Trait '{trait.DisplayName}' may only be taken once.");
                if (trait.DisallowedSizes.Contains(family.Size))
                    errors.Add($"Step 5: Trait '{trait.DisplayName}' cannot be taken by {family.Size} creatures.");
                if (trait.DisallowedChassis.Contains(family.Chassis))
                    errors.Add($"Step 5: Trait '{trait.DisplayName}' cannot be taken by {family.Chassis} creatures.");
                selectedTraits.Add(trait);
            }

            // Step 6: 1 Flaw
            if (!_flaws.TryGetValue(req.FlawId, out var flaw))
                errors.Add($"Step 6: Unknown flaw '{req.FlawId}'.");

            // Step 7: Species + Origin + 5 Trained Skills (cap Rank 2)
            var skills = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in family.StartingSkills)
                IncrementSkill(skills, kvp.Key, kvp.Value);

            if (origin != null && !string.IsNullOrWhiteSpace(origin.SkillBonusName))
                IncrementSkill(skills, origin.SkillBonusName, origin.SkillBonusRank);

            if (req.TrainedSkillPicks.Count != family.StartingSkillCount)
                errors.Add($"Step 7: Must select exactly {family.StartingSkillCount} Trained Skills.");

            foreach (var skill in req.TrainedSkillPicks)
            {
                if (!ValidSkills.Contains(skill))
                    errors.Add($"Step 7: Unknown skill '{skill}'.");
                else
                    IncrementSkill(skills, skill, 1);
            }

            foreach (var kvp in skills)
            {
                if (kvp.Value > family.MaxStartingSkillRank)
                    errors.Add($"Step 7: Starting skill '{kvp.Key}' is Rank {kvp.Value} (max allowed at creation is {family.MaxStartingSkillRank}).");
            }

            // Step 9 & 10: Core & Lair
            if (string.IsNullOrWhiteSpace(req.CoreAppearance))
                errors.Add("Step 9: Core appearance description is required.");
            if (string.IsNullOrWhiteSpace(req.LairDescription))
                errors.Add("Step 10: Choose a starting lair description.");

            if (errors.Count > 0 || origin == null || flaw == null)
                return false;

            foreach (MonsterAttribute attribute in Enum.GetValues<MonsterAttribute>())
                if (attrs.Get(attribute) > 7)
                    errors.Add($"Step 2/4: {attribute} cannot exceed 7 at character creation after species and origin bonuses.");

            if (errors.Count > 0)
                return false;

            const int threatBonus = 0; // Threat Rank F
            var stats = CalculateDerivedStats(family, attrs, origin, selectedTraits, flaw, threatBonus);

            monster = new CreatedMonster
            {
                Name = req.Name.Trim(),
                FamilyId = family.FamilyId,
                OriginId = origin.OriginId,
                ThreatRank = "F",
                ThreatBonus = threatBonus,
                EvolutionStage = 1,
                FinalAttributes = attrs,
                Skills = skills,
                TraitIds = selectedTraits.Select(t => t.TraitId).ToList(),
                FlawId = flaw.FlawId,
                CoreRank = "F",
                CoreAppearance = req.CoreAppearance.Trim(),
                LairDescription = req.LairDescription.Trim(),
                SeedModuleName = family.SeedModule.Name,
                UnusedLairModuleSlots = 2,
                Stats = stats
            };
            return true;
        }
        public DerivedStatistics CalculateDerivedStats(
        MonsterFamilyDef family,
        AttributeBlock attrs,
        OriginDef origin,
        IEnumerable<TraitDef> traits,
        FlawDef flaw,
        int threatBonus)
        {
            int chassisBonus = _chassisBonuses.TryGetValue(family.Chassis, out int cb) ? cb : 0;
            int health = 10 + (attrs.VIT * 4) + chassisBonus + threatBonus;
            int guard = 8 + attrs.AGI;
            int fortitude = 8 + attrs.VIT;
            int resolve = 8 + Math.Max(attrs.INS, attrs.DOM);
            int ward = 8 + attrs.ESS;
            int woundThreshold = 10 + attrs.VIT + chassisBonus;
            int woundLimit = 3 + (int)Math.Floor(attrs.VIT / 2.0);
            int essence = 5 + attrs.ESS + origin.MaxEssenceBonus;
            int soak = 0;
            int movementFt = family.GroundSpeedFt;
            foreach (var trait in traits)
            {
                var m = trait.Modifiers;
                health += m.MaxHealthDelta;
                movementFt += m.MovementFtDelta;
                soak += m.SoakDelta;
                guard += m.GuardDelta;
                fortitude += m.FortitudeDelta;
                resolve += m.ResolveDelta;
                ward += m.WardDelta;
                woundThreshold += m.WoundThresholdDelta;
                woundLimit += m.WoundLimitDelta;
                essence += m.MaxEssenceDelta;
            }
            var fm = flaw.Modifiers;
            health += fm.MaxHealthDelta;
            movementFt = Math.Max(0, movementFt + fm.MovementFtDelta);
            soak += fm.SoakDelta;
            guard += fm.GuardDelta;
            fortitude += fm.FortitudeDelta;
            resolve += fm.ResolveDelta;
            ward += fm.WardDelta;
            woundThreshold += fm.WoundThresholdDelta;
            woundLimit += fm.WoundLimitDelta;
            essence += fm.MaxEssenceDelta;
            int hunger = family.GetBaseHungerRating() * Math.Max(1, flaw.HungerMultiplier);
            int coreCrisisAt = Math.Max(1, woundLimit - flaw.CoreCrisisWoundOffset);
            return new DerivedStatistics
            {
                Health = health,
                Guard = guard,
                Fortitude = fortitude,
                Resolve = resolve,
                Ward = ward,
                WoundThreshold = woundThreshold,
                WoundLimit = woundLimit,
                Essence = essence,
                Soak = soak,
                MovementFt = movementFt,
                HungerRating = hunger,
                CoreCrisisWoundCount = coreCrisisAt
            };
        }
        private static void AddAttribute(AttributeBlock block, MonsterAttribute attr, int delta)
        {
            switch (attr)
            {
                case MonsterAttribute.MIG: block.MIG += delta; break;
                case MonsterAttribute.AGI: block.AGI += delta; break;
                case MonsterAttribute.VIT: block.VIT += delta; break;
                case MonsterAttribute.INS: block.INS += delta; break;
                case MonsterAttribute.ESS: block.ESS += delta; break;
                case MonsterAttribute.DOM: block.DOM += delta; break;
            }
        }
        private static void IncrementSkill(Dictionary<string, int> skills, string name, int amount)
        {
            skills[name] = skills.TryGetValue(name, out int current) ? current + amount : amount;
        }
    }
}
