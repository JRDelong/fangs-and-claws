// Scripts/Core/FlawDef.cs
using System.Text.Json.Serialization;

namespace PortalMonster.Core
{
    public enum FlawCategory
    {
        Physical,
        Core,
        Survival,
        Social,
        Mutation
    }

    public class FlawDef
    {
        [JsonPropertyName("flawId")]
        public string FlawId { get; set; } = string.Empty;

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = string.Empty;

        [JsonPropertyName("category")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public FlawCategory Category { get; set; }

        [JsonPropertyName("effectSummary")]
        public string EffectSummary { get; set; } = string.Empty;

        [JsonPropertyName("hungerMultiplier")]
        public int HungerMultiplier { get; set; } = 1;

        [JsonPropertyName("coreCrisisWoundOffset")]
        public int CoreCrisisWoundOffset { get; set; }

        [JsonPropertyName("modifiers")]
        public StatModifiers Modifiers { get; set; } = new();
    }
}
