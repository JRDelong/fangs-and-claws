// Assets/Scripts/Core/SaveSerializer.cs
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PortalMonster.Core
{
    public enum GameLocation
    {
        Lair,
        Territory,
        HumanWorld
    }

    public class GameSaveData
    {
        [JsonPropertyName("schemaVersion")]
        public int SchemaVersion { get; set; } = 1;

        [JsonPropertyName("savedAtUtc")]
        public DateTime SavedAtUtc { get; set; } = DateTime.UtcNow;

        [JsonPropertyName("monster")]
        public CreatedMonster Monster { get; set; } = new();

        [JsonPropertyName("currentSize")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public SizeCategory CurrentSize { get; set; } = SizeCategory.Small;

        [JsonPropertyName("currentChassis")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ChassisType CurrentChassis { get; set; } = ChassisType.Standard;

        [JsonPropertyName("currentLocation")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public GameLocation CurrentLocation { get; set; } = GameLocation.Lair;

        [JsonPropertyName("evolution")]
        public EvolutionProgress Evolution { get; set; } = new();

        [JsonPropertyName("worldThreat")]
        public WorldThreatState WorldThreat { get; set; } = new();

        [JsonPropertyName("worldTurn")]
        public int WorldTurn { get; set; }

        [JsonPropertyName("sRankAvailability")]
        public SRankAvailabilityState SRankAvailability { get; set; } = new();

        [JsonPropertyName("trustByNation")]
        public Dictionary<string, int> TrustByNation { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        [JsonPropertyName("lair")]
        public LairState Lair { get; set; } = new();

        [JsonPropertyName("territoryMap")]
        public TerritoryGridState TerritoryMap { get; set; } = new();

        [JsonPropertyName("bodyTintHex")]
        public string? BodyTintHex { get; set; }
    }

    public static class SaveSerializer
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static string Serialize(GameSaveData save)
        {
            if (save == null)
                throw new ArgumentNullException(nameof(save));

            save.Lair.Ratings.ClampAll();
            save.SavedAtUtc = DateTime.UtcNow;
            return JsonSerializer.Serialize(save, JsonOptions);
        }

        public static bool TryDeserialize(
            string json,
            out GameSaveData? save,
            out string error)
        {
            save = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Save file is empty.";
                return false;
            }

            try
            {
                var parsed = JsonSerializer.Deserialize<GameSaveData>(json, JsonOptions);
                if (parsed == null || string.IsNullOrWhiteSpace(parsed.Monster.FamilyId))
                {
                    error = "Save file is missing monster data.";
                    return false;
                }

                parsed.Lair.Ratings.ClampAll();
                save = parsed;
                error = string.Empty;
                return true;
            }
            catch (JsonException ex)
            {
                error = $"Corrupt save JSON: {ex.Message}";
                return false;
            }
        }
    }
}

