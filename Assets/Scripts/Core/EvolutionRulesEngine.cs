// Assets/Scripts/Core/EvolutionRulesEngine.cs
using System;
using System.Collections.Generic;
using System.Linq;

namespace PortalMonster.Core
{
    public class EvolutionProgress
    {
        public int EvolutionPoints { get; set; }
        public int TraitsPurchasedSinceCreation { get; set; } = -1;
        public string CurrentFormName { get; set; } = string.Empty;
        public string CurrentFormId { get; set; } = string.Empty;
        public string CurrentPathId { get; set; } = string.Empty;
        public Dictionary<string, int> Materials { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public class EvolutionRulesEngine
    {
        private readonly Dictionary<string, TraitDef> _traits;
        private readonly Dictionary<string, FlawDef> _flaws;
        private readonly CharacterCreationEngine _creationEngine;

        public EvolutionRulesEngine(
            IEnumerable<TraitDef> traits,
            IEnumerable<FlawDef> flaws,
            CharacterCreationEngine creationEngine)
        {
            _traits = traits.ToDictionary(t => t.TraitId, StringComparer.OrdinalIgnoreCase);
            _flaws = flaws.ToDictionary(f => f.FlawId, StringComparer.OrdinalIgnoreCase);
            _creationEngine = creationEngine;
        }

        public Dictionary<string, int> CountEvolutionTags(CreatedMonster monster)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var traitId in monster.TraitIds)
            {
                if (!_traits.TryGetValue(traitId, out var trait))
                    continue;

                foreach (var tag in trait.EvolutionTags)
                    counts[tag] = counts.TryGetValue(tag, out int n) ? n + 1 : 1;
            }
            return counts;
        }

        public bool CanEvolve(
            CreatedMonster monster,
            EvolutionProgress progress,
            EvolutionFormDef targetForm,
            out List<string> reasons)
        {
            reasons = new List<string>();

            if (!string.Equals(monster.FamilyId, targetForm.FamilyId, StringComparison.OrdinalIgnoreCase))
                reasons.Add($"Form '{targetForm.DisplayName}' belongs to '{targetForm.FamilyId}', not '{monster.FamilyId}'.");

            if (monster.EvolutionStage >= targetForm.RequiredStage)
                reasons.Add($"Already at Evolution Stage {monster.EvolutionStage}.");

            string currentFormId = string.IsNullOrWhiteSpace(progress.CurrentFormId)
                ? monster.FamilyId
                : progress.CurrentFormId;
            if (!string.IsNullOrWhiteSpace(targetForm.RequiredPreviousFormId) &&
                !string.Equals(currentFormId, targetForm.RequiredPreviousFormId, StringComparison.OrdinalIgnoreCase))
            {
                reasons.Add($"This evolution follows '{targetForm.RequiredPreviousFormId}', but the current form is '{currentFormId}'.");
            }

            if (progress.EvolutionPoints < targetForm.EpCost)
                reasons.Add($"Need {targetForm.EpCost} EP (have {progress.EvolutionPoints}).");

            int requiredPurchases = Math.Max(0, targetForm.RequiredStage);
            int purchased = Math.Max(0, progress.TraitsPurchasedSinceCreation);
            if (purchased < requiredPurchases)
                reasons.Add($"Need {requiredPurchases} traits purchased after creation for Stage {targetForm.RequiredStage} (have {purchased}).");

            var tagCounts = CountEvolutionTags(monster);
            foreach (var req in targetForm.RequiredTagCounts)
            {
                int owned = tagCounts.TryGetValue(req.Key, out int c) ? c : 0;
                if (owned < req.Value)
                    reasons.Add($"Need {req.Value} '{req.Key}' Evolution Tag(s) (have {owned}).");
            }

            foreach (var traitId in targetForm.RequiredTraitIds)
            {
                if (!monster.TraitIds.Contains(traitId, StringComparer.OrdinalIgnoreCase))
                    reasons.Add($"Missing required trait '{traitId}'.");
            }

            foreach (var mat in targetForm.RequiredMaterials)
            {
                int have = progress.Materials.TryGetValue(mat.Key, out int m) ? m : 0;
                if (have < mat.Value)
                    reasons.Add($"Need {mat.Value} {mat.Key} (have {have}).");
            }

            if (targetForm.NewChassis == ChassisType.Titanic &&
                monster.TraitIds.Any(id => _traits.TryGetValue(id, out var t) &&
                                           t.DisallowedChassis.Contains(ChassisType.Titanic)))
            {
                reasons.Add("Cannot evolve into a Titanic chassis while possessing a trait disallowed for Titanic creatures (such as Wings).");
            }

            return reasons.Count == 0;
        }

        public bool TryEvolve(
            CreatedMonster monster,
            MonsterFamilyDef family,
            OriginDef origin,
            EvolutionProgress progress,
            EvolutionFormDef targetForm,
            out List<string> errors)
        {
            if (!CanEvolve(monster, progress, targetForm, out errors))
                return false;

            progress.EvolutionPoints -= targetForm.EpCost;
            foreach (var mat in targetForm.RequiredMaterials)
                progress.Materials[mat.Key] -= mat.Value;

            monster.EvolutionStage = targetForm.RequiredStage;
            if (!string.IsNullOrWhiteSpace(targetForm.NewThreatRank))
                monster.ThreatRank = targetForm.NewThreatRank;
            if (targetForm.NewThreatBonus.HasValue)
                monster.ThreatBonus = targetForm.NewThreatBonus.Value;
            monster.FinalAttributes += targetForm.AttributeGains;
            progress.CurrentFormName = targetForm.DisplayName;
            progress.CurrentFormId = targetForm.FormId;
            progress.CurrentPathId = targetForm.PathId;

            if (targetForm.ClearsFlawIds.Contains(monster.FlawId, StringComparer.OrdinalIgnoreCase))
                monster.FlawId = string.Empty;

            var activeFamilySnapshot = new MonsterFamilyDef
            {
                FamilyId = family.FamilyId,
                DisplayName = targetForm.DisplayName,
                CreatureType = family.CreatureType,
                Chassis = targetForm.NewChassis,
                Size = targetForm.NewSize,
                GroundSpeedFt = family.GroundSpeedFt
            };

            var activeTraits = monster.TraitIds
                .Where(_traits.ContainsKey)
                .Select(id => _traits[id]);

            var activeFlaw = !string.IsNullOrEmpty(monster.FlawId) &&
                             _flaws.TryGetValue(monster.FlawId, out var flaw)
                ? flaw
                : new FlawDef();

            monster.Stats = _creationEngine.CalculateDerivedStats(
                activeFamilySnapshot,
                monster.FinalAttributes,
                origin,
                activeTraits,
                activeFlaw,
                monster.ThreatBonus);

            return true;
        }
    }
}
