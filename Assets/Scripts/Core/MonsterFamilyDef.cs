// Scripts/Core/MonsterFamilyDef.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace PortalMonster.Core
{
    public enum MonsterAttribute { MIG, AGI, VIT, INS, ESS, DOM }
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum ChassisType { Fragile, Light, Standard, Heavy, Titanic }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum SizeCategory { Tiny, Small, Medium, Large, Huge }

    public class MundaneCoverProfile
    {
        [JsonPropertyName("baseCoverTier")]
        public int BaseCoverTier { get; set; } = 0;

        [JsonPropertyName("coverLabel")]
        public string CoverLabel { get; set; } = string.Empty;

        [JsonPropertyName("coveredSkills")]
        public List<string> CoveredSkills { get; set; } = new() { "Prowl", "Guile", "Scouting" };
    }

    public class AttributeBlock
    {
        [JsonPropertyName("mig")] public int MIG { get; set; }
        [JsonPropertyName("agi")] public int AGI { get; set; }
        [JsonPropertyName("vit")] public int VIT { get; set; }
        [JsonPropertyName("ins")] public int INS { get; set; }
        [JsonPropertyName("ess")] public int ESS { get; set; }
        [JsonPropertyName("dom")] public int DOM { get; set; }

        public int Get(MonsterAttribute attr) => attr switch
        {
            MonsterAttribute.MIG => MIG,
            MonsterAttribute.AGI => AGI,
            MonsterAttribute.VIT => VIT,
            MonsterAttribute.INS => INS,
            MonsterAttribute.ESS => ESS,
            MonsterAttribute.DOM => DOM,
            _ => throw new ArgumentOutOfRangeException(nameof(attr))
        };

        public static AttributeBlock operator +(AttributeBlock a, AttributeBlock b) => new()
        {
            MIG = a.MIG + b.MIG,
            AGI = a.AGI + b.AGI,
            VIT = a.VIT + b.VIT,
            INS = a.INS + b.INS,
            ESS = a.ESS + b.ESS,
            DOM = a.DOM + b.DOM
        };
    }

    public class NaturalAttackDef
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("damageCategory")]
        public string DamageCategory { get; set; } = "Light";

        [JsonPropertyName("targetDefense")]
        public string TargetDefense { get; set; } = "Guard";

        [JsonPropertyName("surgeEffect")]
        public string SurgeEffect { get; set; } = string.Empty;
    }

    public class SeedModuleDef
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("bonuses")]
        public Dictionary<string, int> Bonuses { get; set; } = new();

        [JsonPropertyName("notes")]
        public string Notes { get; set; } = string.Empty;
    }

    public class MonsterFamilyDef
    {
        public static readonly int[] PredatorArray = { 4, 3, 3, 2, 2, 1 };

        [JsonPropertyName("familyId")]
        public string FamilyId { get; set; } = string.Empty;

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = string.Empty;

        [JsonPropertyName("speciesConcept")]
        public string SpeciesConcept { get; set; } = string.Empty;

        [JsonPropertyName("creatureType")]
        public string CreatureType { get; set; } = string.Empty;

        [JsonPropertyName("startingTraitCount")]
        public int StartingTraitCount { get; set; } = 3;

        [JsonPropertyName("startingFlawCount")]
        public int StartingFlawCount { get; set; } = 1;

        [JsonPropertyName("startingSkillCount")]
        public int StartingSkillCount { get; set; } = 5;

        [JsonPropertyName("maxStartingSkillRank")]
        public int MaxStartingSkillRank { get; set; } = 2;

        [JsonPropertyName("chassis")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ChassisType Chassis { get; set; } = ChassisType.Standard;

        [JsonPropertyName("size")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public SizeCategory Size { get; set; } = SizeCategory.Small;

        [JsonPropertyName("groundSpeedFt")]
        public int GroundSpeedFt { get; set; } = 30;

        [JsonPropertyName("alternateSpeedsFt")]
        public Dictionary<string, int> AlternateSpeedsFt { get; set; } = new();

        [JsonPropertyName("attributeShifts")]
        public AttributeBlock AttributeShifts { get; set; } = new();

        [JsonPropertyName("senses")]
        public List<string> Senses { get; set; } = new();

        [JsonPropertyName("startingSkills")]
        public Dictionary<string, int> StartingSkills { get; set; } = new();

        [JsonPropertyName("naturalAttack")]
        public NaturalAttackDef NaturalAttack { get; set; } = new();

        [JsonPropertyName("speciesFeatures")]
        public List<string> SpeciesFeatures { get; set; } = new();

        [JsonPropertyName("seedModule")]
        public SeedModuleDef SeedModule { get; set; } = new();

        [JsonPropertyName("defaultEvolutionPath")]
        public List<string> DefaultEvolutionPath { get; set; } = new();

        [JsonPropertyName("variantEvolutions")]
        public List<string> VariantEvolutions { get; set; } = new();

        [JsonPropertyName("mundaneCover")]
        public MundaneCoverProfile MundaneCover { get; set; } = new();

        [JsonPropertyName("preferredTerrains")]
        public List<string> PreferredTerrains { get; set; } = new();


        public int GetBaseHungerRating() => Size switch
        {
            SizeCategory.Tiny => 1,
            SizeCategory.Small => 2,
            SizeCategory.Medium => 3,
            SizeCategory.Large => 4,
            SizeCategory.Huge => 5,
            _ => 2
        };

        public bool IsValid(out string error)
        {
            if (string.IsNullOrWhiteSpace(FamilyId))
            {
                error = "familyId is required.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(DisplayName) || string.IsNullOrWhiteSpace(CreatureType) ||
                string.IsNullOrWhiteSpace(SpeciesConcept))
            {
                error = $"Family '{FamilyId}': displayName, creatureType, and speciesConcept are required.";
                return false;
            }
            if (DefaultEvolutionPath == null || DefaultEvolutionPath.Count < 5 ||
                !string.Equals(DefaultEvolutionPath[0], DisplayName, StringComparison.OrdinalIgnoreCase) ||
                DefaultEvolutionPath.Any(string.IsNullOrWhiteSpace))
            {
                error = $"Family '{FamilyId}': the default evolution path must start with the species and include forms for Stages 5, 10, 15, and 20.";
                return false;
            }
            if (VariantEvolutions == null || VariantEvolutions.Count < 3 ||
                VariantEvolutions.Any(string.IsNullOrWhiteSpace))
            {
                error = $"Family '{FamilyId}': at least three named variant evolutions are required.";
                return false;
            }
            if (StartingTraitCount != 3 || StartingFlawCount != 1)
            {
                error = $"Family '{FamilyId}': creation rules require 3 starting traits and 1 flaw.";
                return false;
            }
            if (StartingSkillCount != 5 || MaxStartingSkillRank != 2)
            {
                error = $"Family '{FamilyId}': beginning species must use five trained skills with a maximum starting rank of two.";
                return false;
            }
            if (SpeciesFeatures == null || SpeciesFeatures.Count != 2)
            {
                error = $"Family '{FamilyId}': beginning species must define exactly two species features.";
                return false;
            }
            if (StartingSkills == null || StartingSkills.Count != 2)
            {
                error = $"Family '{FamilyId}': beginning species must define exactly two starting skills.";
                return false;
            }
            if (AttributeShifts == null ||
                new[] { AttributeShifts.MIG, AttributeShifts.AGI, AttributeShifts.VIT,
                    AttributeShifts.INS, AttributeShifts.ESS, AttributeShifts.DOM }.Count(value => value > 0) != 2)
            {
                error = $"Family '{FamilyId}': beginning species must grant exactly two attribute bonuses.";
                return false;
            }
            if (NaturalAttack == null || string.IsNullOrWhiteSpace(NaturalAttack.Name) ||
                SeedModule == null || string.IsNullOrWhiteSpace(SeedModule.Name))
            {
                error = $"Family '{FamilyId}': a natural attack and species seed module are required.";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}

