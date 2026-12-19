// Scripts/Core/OriginDef.cs
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace PortalMonster.Core
{
    public class OriginDef
    {
        [JsonPropertyName("originId")]
        public string OriginId { get; set; } = string.Empty;

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = string.Empty;

        [JsonPropertyName("skillBonusName")]
        public string SkillBonusName { get; set; } = string.Empty;

        [JsonPropertyName("skillBonusRank")]
        public int SkillBonusRank { get; set; } = 1;

        [JsonPropertyName("featureName")]
        public string FeatureName { get; set; } = string.Empty;

        [JsonPropertyName("featureEffect")]
        public string FeatureEffect { get; set; } = string.Empty;

        [JsonPropertyName("grantsBonusAttributePoint")]
        public bool GrantsBonusAttributePoint { get; set; }

        [JsonPropertyName("maxAttributeWithOriginBonus")]
        public int MaxAttributeWithOriginBonus { get; set; } = 7;

        [JsonPropertyName("maxEssenceBonus")]
        public int MaxEssenceBonus { get; set; }

        [JsonPropertyName("suggestedPersonality")]
        public List<string> SuggestedPersonality { get; set; } = new();

        [JsonPropertyName("evolutionInfluences")]
        public List<string> EvolutionInfluences { get; set; } = new();
    }
}
