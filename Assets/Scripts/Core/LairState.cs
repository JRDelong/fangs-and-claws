// Assets/Scripts/Core/LairState.cs
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace PortalMonster.Core
{
    public class InstalledModule
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("isSeedModule")]
        public bool IsSeedModule { get; set; }

        [JsonPropertyName("bonuses")]
        public Dictionary<string, int> Bonuses { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        [JsonPropertyName("notes")]
        public string Notes { get; set; } = string.Empty;
    }

    public class TerritoryRatings
    {
        [JsonPropertyName("food")]
        public int Food { get; set; } = 3;

        [JsonPropertyName("resources")]
        public int Resources { get; set; } = 3;

        [JsonPropertyName("danger")]
        public int Danger { get; set; } = 2;

        [JsonPropertyName("stability")]
        public int Stability { get; set; } = 5;

        public void ClampAll()
        {
            Food = Math.Clamp(Food, 1, 10);
            Resources = Math.Clamp(Resources, 1, 10);
            Danger = Math.Clamp(Danger, 1, 10);
            Stability = Math.Clamp(Stability, 1, 10);
        }
    }

    public class LairState
    {
        [JsonPropertyName("hasCoreChamber")]
        public bool HasCoreChamber { get; set; } = true;

        [JsonPropertyName("totalModuleSlots")]
        public int TotalModuleSlots { get; set; } = 2;

        [JsonPropertyName("modules")]
        public List<InstalledModule> Modules { get; set; } = new();

        [JsonPropertyName("ratings")]
        public TerritoryRatings Ratings { get; set; } = new();

        [JsonPropertyName("stockpile")]
        public Dictionary<string, int> Stockpile { get; set; } =
            new(StringComparer.OrdinalIgnoreCase);

        public int UnusedModuleSlots
        {
            get
            {
                int built = 0;
                foreach (var mod in Modules)
                {
                    if (!mod.IsSeedModule)
                        built++;
                }
                return Math.Max(0, TotalModuleSlots - built);
            }
        }

        public static LairState CreateStarter(MonsterFamilyDef family)
        {
            var lair = new LairState
            {
                HasCoreChamber = true,
                TotalModuleSlots = 2,
                Ratings = new TerritoryRatings()
            };

            if (!string.IsNullOrWhiteSpace(family.SeedModule.Name))
            {
                lair.Modules.Add(new InstalledModule
                {
                    Name = family.SeedModule.Name,
                    IsSeedModule = true,
                    Bonuses = new Dictionary<string, int>(
                        family.SeedModule.Bonuses,
                        StringComparer.OrdinalIgnoreCase),
                    Notes = family.SeedModule.Notes
                });
            }

            return lair;
        }

        public bool TryInstallModule(InstalledModule module, out string error)
        {
            if (string.IsNullOrWhiteSpace(module.Name))
            {
                error = "Module name is required.";
                return false;
            }
            if (!module.IsSeedModule && UnusedModuleSlots <= 0)
            {
                error = "No unused module slots remaining in the lair.";
                return false;
            }

            Modules.Add(module);
            error = string.Empty;
            return true;
        }
    }
}

