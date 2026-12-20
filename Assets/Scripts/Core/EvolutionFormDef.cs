// Assets/Scripts/Core/EvolutionFormDef.cs
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace PortalMonster.Core
{
    public class EvolutionFormDef
    {
        [JsonPropertyName("formId")]
        public string FormId { get; set; } = string.Empty;

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = string.Empty;

        [JsonPropertyName("familyId")]
        public string FamilyId { get; set; } = string.Empty;

        [JsonPropertyName("pathId")]
        public string PathId { get; set; } = string.Empty;

        [JsonPropertyName("requiredPreviousFormId")]
        public string RequiredPreviousFormId { get; set; } = string.Empty;

        [JsonPropertyName("isVariant")]
        public bool IsVariant { get; set; }

        [JsonPropertyName("requiredStage")]
        public int RequiredStage { get; set; } = 5;

        [JsonPropertyName("newThreatRank")]
        public string NewThreatRank { get; set; } = string.Empty;

        [JsonPropertyName("newThreatBonus")]
        public int? NewThreatBonus { get; set; }

        [JsonPropertyName("newSize")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public SizeCategory NewSize { get; set; } = SizeCategory.Medium;

        [JsonPropertyName("newChassis")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ChassisType NewChassis { get; set; } = ChassisType.Heavy;

        [JsonPropertyName("epCost")]
        public int EpCost { get; set; }

        [JsonPropertyName("requiredTagCounts")]
        public Dictionary<string, int> RequiredTagCounts { get; set; } = new();

        [JsonPropertyName("requiredTraitIds")]
        public List<string> RequiredTraitIds { get; set; } = new();

        [JsonPropertyName("requiredMaterials")]
        public Dictionary<string, int> RequiredMaterials { get; set; } = new();

        [JsonPropertyName("clearsFlawIds")]
        public List<string> ClearsFlawIds { get; set; } = new();

        [JsonPropertyName("attributeGains")]
        public AttributeBlock AttributeGains { get; set; } = new();
    }
}
