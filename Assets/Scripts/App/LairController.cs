// Assets/Scripts/App/LairController.cs
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public partial class LairController : Node
    {
        [Signal]
        public delegate void LairChangedEventHandler();

        [Signal]
        public delegate void ActionFailedEventHandler(string reason);

        public GameSaveData? ActiveSave { get; private set; }
        public Color? BodyTint { get; private set; }

        public bool HasLoadedLair => ActiveSave != null;

        public void InitializeNewLair(
            CreatedMonster monster,
            MonsterFamilyDef family,
            Color? bodyTint = null,
            bool saveImmediately = true)
        {
            ActiveSave = new GameSaveData
            {
                Monster = monster,
                CurrentSize = family.Size,
                CurrentChassis = family.Chassis,
                Evolution = new EvolutionProgress
                {
                    EvolutionPoints = 0,
                    CurrentFormName = family.DefaultEvolutionPath.FirstOrDefault() ?? family.DisplayName,
                    CurrentFormId = family.FamilyId
                },
                Lair = LairState.CreateStarter(family)
            };

            BodyTint = bodyTint;

            if (saveImmediately)
                SaveNow();

            EmitSignal(SignalName.LairChanged);
        }

        public bool LoadFromDisk(out string error)
        {
            if (!GodotSaveStore.TryLoad(out GameSaveData? loaded, out Color? tint, out error) || loaded == null)
                return false;

            ActiveSave = loaded;
            BodyTint = tint;
            EmitSignal(SignalName.LairChanged);
            return true;
        }

        public void AddResource(string resourceName, int amount, bool autoSave = true)
        {
            if (ActiveSave == null || string.IsNullOrWhiteSpace(resourceName) || amount == 0)
                return;

            var stockpile = ActiveSave.Lair.Stockpile;
            int current = stockpile.TryGetValue(resourceName, out int existing) ? existing : 0;
            stockpile[resourceName] = Math.Max(0, current + amount);

            if (autoSave)
                SaveNow();

            EmitSignal(SignalName.LairChanged);
        }

        public int GetResourceCount(string resourceName)
        {
            if (ActiveSave == null || string.IsNullOrWhiteSpace(resourceName))
                return 0;

            return ActiveSave.Lair.Stockpile.TryGetValue(resourceName, out int count) ? count : 0;
        }

        public Dictionary<string, int> GetAdjustedBuildCost(Dictionary<string, int> baseCosts)
        {
            var adjusted = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            bool hasBuilderTrait = ActiveSave != null &&
                ActiveSave.Monster.TraitIds.Contains("builder", StringComparer.OrdinalIgnoreCase);

            // Chapter 8 Builder trait: reduce Module construction cost by 1 Resource.
            bool discountApplied = false;
            foreach (var kvp in baseCosts)
            {
                int cost = Math.Max(0, kvp.Value);
                if (hasBuilderTrait && !discountApplied && cost > 0)
                {
                    cost -= 1;
                    discountApplied = true;
                }
                adjusted[kvp.Key] = cost;
            }

            return adjusted;
        }

        public bool TryBuildModule(
            string moduleName,
            Dictionary<string, int> baseResourceCosts,
            Dictionary<string, int>? bonuses = null,
            string notes = "")
        {
            if (ActiveSave == null)
            {
                EmitSignal(SignalName.ActionFailed, "No active lair loaded.");
                return false;
            }

            LairState lair = ActiveSave.Lair;
            if (lair.UnusedModuleSlots <= 0)
            {
                EmitSignal(SignalName.ActionFailed, "No unused module slots remaining. Expand the lair first.");
                return false;
            }

            Dictionary<string, int> finalCosts = GetAdjustedBuildCost(baseResourceCosts);
            foreach (var cost in finalCosts)
            {
                int owned = GetResourceCount(cost.Key);
                if (owned < cost.Value)
                {
                    EmitSignal(SignalName.ActionFailed, $"Need {cost.Value} {cost.Key} (have {owned}).");
                    return false;
                }
            }

            var newModule = new InstalledModule
            {
                Name = moduleName.Trim(),
                IsSeedModule = false,
                Bonuses = bonuses != null
                    ? new Dictionary<string, int>(bonuses, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                Notes = notes
            };

            if (!lair.TryInstallModule(newModule, out string error))
            {
                EmitSignal(SignalName.ActionFailed, error);
                return false;
            }

            foreach (var cost in finalCosts)
                lair.Stockpile[cost.Key] = GetResourceCount(cost.Key) - cost.Value;

            SaveNow();
            EmitSignal(SignalName.LairChanged);
            return true;
        }

        public bool TryExpandModuleSlots(int extraSlots, Dictionary<string, int> resourceCosts)
        {
            if (ActiveSave == null || extraSlots <= 0)
            {
                EmitSignal(SignalName.ActionFailed, "Invalid lair expansion request.");
                return false;
            }

            foreach (var cost in resourceCosts)
            {
                int owned = GetResourceCount(cost.Key);
                if (owned < cost.Value)
                {
                    EmitSignal(SignalName.ActionFailed, $"Need {cost.Value} {cost.Key} to expand (have {owned}).");
                    return false;
                }
            }

            foreach (var cost in resourceCosts)
                ActiveSave.Lair.Stockpile[cost.Key] = GetResourceCount(cost.Key) - cost.Value;

            ActiveSave.Lair.TotalModuleSlots += extraSlots;
            SaveNow();
            EmitSignal(SignalName.LairChanged);
            return true;
        }

        public void AdjustTerritoryRatings(int foodDelta = 0, int resourcesDelta = 0, int dangerDelta = 0, int stabilityDelta = 0)
        {
            if (ActiveSave == null)
                return;

            TerritoryRatings r = ActiveSave.Lair.Ratings;
            r.Food += foodDelta;
            r.Resources += resourcesDelta;
            r.Danger += dangerDelta;
            r.Stability += stabilityDelta;
            r.ClampAll();

            SaveNow();
            EmitSignal(SignalName.LairChanged);
        }

        public int GetTotalModuleBonus(string bonusKey)
        {
            if (ActiveSave == null || string.IsNullOrWhiteSpace(bonusKey))
                return 0;

            int total = 0;
            foreach (InstalledModule mod in ActiveSave.Lair.Modules)
            {
                if (mod.Bonuses.TryGetValue(bonusKey, out int val))
                    total += val;
            }
            return total;
        }

        public bool SaveNow()
        {
            return ActiveSave != null && GodotSaveStore.Save(ActiveSave, BodyTint);
        }
    }
}
