// Scripts/Core/TraitDef.cs
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace PortalMonster.Core
{
    public enum TraitCategory
    {
        Physical,
        Predatory,
        Defensive,
        Movement,
        Essence,
        Social,
        Core,
        Lair,
        Minion,
        Evolution
    }

    public class StatModifiers
    {
        [JsonPropertyName("maxHealthDelta")] public int MaxHealthDelta { get; set; }
        [JsonPropertyName("movementFtDelta")] public int MovementFtDelta { get; set; }
        [JsonPropertyName("soakDelta")] public int SoakDelta { get; set; }
        [JsonPropertyName("guardDelta")] public int GuardDelta { get; set; }
        [JsonPropertyName("fortitudeDelta")] public int FortitudeDelta { get; set; }
        [JsonPropertyName("resolveDelta")] public int ResolveDelta { get; set; }
        [JsonPropertyName("wardDelta")] public int WardDelta { get; set; }
        [JsonPropertyName("woundThresholdDelta")] public int WoundThresholdDelta { get; set; }
        [JsonPropertyName("woundLimitDelta")] public int WoundLimitDelta { get; set; }
        [JsonPropertyName("maxEssenceDelta")] public int MaxEssenceDelta { get; set; }
    }

    public class TraitDef
    {
        [JsonPropertyName("traitId")]
        public string TraitId { get; set; } = string.Empty;

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = string.Empty;

        [JsonPropertyName("category")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public TraitCategory Category { get; set; }

        [JsonPropertyName("effectSummary")]
        public string EffectSummary { get; set; } = string.Empty;

        [JsonPropertyName("canTakeMultipleTimes")]
        public bool CanTakeMultipleTimes { get; set; }

        [JsonPropertyName("disallowedSizes")]
        public List<SizeCategory> DisallowedSizes { get; set; } = new();

        [JsonPropertyName("disallowedChassis")]
        public List<ChassisType> DisallowedChassis { get; set; } = new();

        [JsonPropertyName("evolutionTags")]
        public List<string> EvolutionTags { get; set; } = new();

        [JsonPropertyName("prerequisiteTraitIds")]
        public List<string> PrerequisiteTraitIds { get; set; } = new();

        [JsonPropertyName("modifiers")]
        public StatModifiers Modifiers { get; set; } = new();
    }
}
