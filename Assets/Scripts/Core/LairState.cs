// Assets/Scripts/Core/LairState.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace PortalMonster.Core
{
    public sealed class TerritoryBiomeDef
    {
        public string Id { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public string MapDescription { get; init; } = string.Empty;
        public int MapRow { get; init; }
        public int MapColumn { get; init; }
    }

    public static class TerritoryBiomeCatalog
    {
        public static IReadOnlyList<TerritoryBiomeDef> All { get; } = new List<TerritoryBiomeDef>
        {
            new() { Id = "forest", DisplayName = "Forest", MapDescription = "Woodland, roots, and undergrowth", MapRow = 0, MapColumn = 0 },
            new() { Id = "mountains", DisplayName = "Mountains", MapDescription = "Highlands, cliffs, and rocky slopes", MapRow = 0, MapColumn = 1 },
            new() { Id = "shore", DisplayName = "Shore", MapDescription = "Coastline, beaches, and tidal ground", MapRow = 0, MapColumn = 2 },
            new() { Id = "urban", DisplayName = "Urban", MapDescription = "Dense streets, alleys, and rooftops", MapRow = 1, MapColumn = 0 },
            new() { Id = "ruins", DisplayName = "Ruins", MapDescription = "Abandoned structures and broken streets", MapRow = 1, MapColumn = 1 },
            new() { Id = "cave", DisplayName = "Cave", MapDescription = "Caverns, tunnels, and fissures", MapRow = 1, MapColumn = 2 },
            new() { Id = "swamp", DisplayName = "Swamp", MapDescription = "Wetlands, bogs, and marsh", MapRow = 2, MapColumn = 1 }
        };
    }

    public sealed class TerritoryGridState
    {
        public const int MapWidth = 9;
        public const int MapHeight = 9;
        public const int StartX = 4;
        public const int StartY = 4;

        [JsonPropertyName("worldSeed")]
        public int WorldSeed { get; set; } = Random.Shared.Next(1, int.MaxValue);

        [JsonPropertyName("startingBiomeId")]
        public string StartingBiomeId { get; set; } = string.Empty;

        [JsonPropertyName("playerX")]
        public int PlayerX { get; set; } = StartX;

        [JsonPropertyName("playerY")]
        public int PlayerY { get; set; } = StartY;

        [JsonPropertyName("exploredCellIds")]
        public List<int> ExploredCellIds { get; set; } = new();

        public bool IsExplored(int x, int y) => ExploredCellIds.Contains(ToCellId(x, y));

        public void Reveal(int x, int y)
        {
            if (!ExploredCellIds.Contains(ToCellId(x, y)))
                ExploredCellIds.Add(ToCellId(x, y));
        }

        public static int ToCellId(int x, int y) => y * MapWidth + x;

        public static TerritoryGridState CreateFor(MonsterFamilyDef family)
        {
            string startBiome = family.PreferredTerrains.FirstOrDefault() ?? TerritoryBiomeCatalog.All[0].Id;
            var state = new TerritoryGridState { StartingBiomeId = startBiome };
            state.Reveal(StartX, StartY);
            return state;
        }
    }

    public static class TerritoryGridGenerator
    {
        private static readonly (int X, int Y)[] BiomeHeartlands =
        {
            (1, 1), (4, 1), (7, 1), (1, 4), (4, 4), (7, 4), (4, 7)
        };

        public static TerritoryBiomeDef GetBiomeAt(TerritoryGridState state, int x, int y)
        {
            if (x == TerritoryGridState.StartX && y == TerritoryGridState.StartY)
            {
                TerritoryBiomeDef? start = TerritoryBiomeCatalog.All.FirstOrDefault(
                    biome => string.Equals(biome.Id, state.StartingBiomeId, StringComparison.OrdinalIgnoreCase));
                if (start != null) return start;
            }

            double bestDistance = double.MaxValue;
            TerritoryBiomeDef result = TerritoryBiomeCatalog.All[0];
            for (int i = 0; i < TerritoryBiomeCatalog.All.Count; i++)
            {
                TerritoryBiomeDef biome = TerritoryBiomeCatalog.All[i];
                (int centerX, int centerY) = BiomeHeartlands[i];
                double dx = x - centerX;
                double dy = y - centerY;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                int jitterSeed = unchecked(state.WorldSeed + x * 73856093 + y * 19349663 + i * 83492791);
                distance += new Random(jitterSeed).NextDouble() * 0.8;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    result = biome;
                }
            }
            return result;
        }
    }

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

        [JsonPropertyName("territoryId")]
        public string TerritoryId { get; set; } = string.Empty;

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

