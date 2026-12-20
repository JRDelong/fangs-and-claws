// Scripts/App/GameDataLoader.cs
using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public static class GameDataLoader
    {
        public const string DataRoot = "res://Assets/Data";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public static CharacterCreationEngine CreateEngineFromRes(
            Dictionary<ChassisType, int>? chassisBonuses = null)
        {
            var families = LoadFamilies($"{DataRoot}/Families");
            var origins = LoadList<OriginDef>($"{DataRoot}/origins.json");
            var traits = LoadList<TraitDef>($"{DataRoot}/traits.json");
            var flaws = LoadList<FlawDef>($"{DataRoot}/flaws.json");

            return new CharacterCreationEngine(families, origins, traits, flaws, chassisBonuses);
        }

        public static Dictionary<string, SpellTagGroup> LoadSpellTagGroups() =>
            LoadDictionary<SpellTagGroup>($"{DataRoot}/spell_tags.json");

        public static ThreatRulesetDef LoadThreatRuleset()
        {
            string json = ReadResText($"{DataRoot}/threat_levels.json");
            return JsonSerializer.Deserialize<ThreatRulesetDef>(json, JsonOptions)
                ?? throw new InvalidOperationException("Failed to deserialize threat_levels.json");
        }

        public static List<SRankHunterDef> LoadSRankHunters() =>
            LoadList<SRankHunterDef>($"{DataRoot}/s_rank_hunters.json");

        public static List<NationDef> LoadNations() =>
            LoadList<NationDef>($"{DataRoot}/nations.json");

        public static List<MonsterFamilyDef> LoadFamilies(string folderPath)
        {
            var result = new List<MonsterFamilyDef>();
            using var dir = DirAccess.Open(folderPath);
            if (dir == null)
                throw new InvalidOperationException($"Could not open directory: {folderPath}");

            dir.ListDirBegin();
            string fileName = dir.GetNext();
            while (!string.IsNullOrEmpty(fileName))
            {
                if (!dir.CurrentIsDir() && fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    string fullPath = $"{folderPath.TrimEnd('/')}/{fileName}";
                    string json = ReadResText(fullPath);
                    var family = JsonSerializer.Deserialize<MonsterFamilyDef>(json, JsonOptions)
                        ?? throw new InvalidOperationException($"Failed to deserialize {fullPath}");

                    if (!family.IsValid(out string error))
                        throw new InvalidOperationException($"Invalid species file '{fileName}': {error}");

                    result.Add(family);
                }

                fileName = dir.GetNext();
            }
            dir.ListDirEnd();

            return result;
        }

        private static List<T> LoadList<T>(string filePath)
        {
            string json = ReadResText(filePath);
            return JsonSerializer.Deserialize<List<T>>(json, JsonOptions)
                ?? throw new InvalidOperationException($"Failed to deserialize list from {filePath}");
        }

        private static Dictionary<string, T> LoadDictionary<T>(string filePath)
        {
            string json = ReadResText(filePath);
            return JsonSerializer.Deserialize<Dictionary<string, T>>(json, JsonOptions)
                ?? throw new InvalidOperationException($"Failed to deserialize dictionary from {filePath}");
        }

        private static string ReadResText(string filePath)
        {
            using var file = FileAccess.Open(filePath, FileAccess.ModeFlags.Read);
            if (file == null)
                throw new InvalidOperationException(
                    $"Could not open '{filePath}' (Godot error: {FileAccess.GetOpenError()}).");

            return file.GetAsText();
        }
    }
}
