// Assets/Scripts/App/EvolutionTreeController.cs
using Godot;
using PortalMonster.Core;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace PortalMonster.App
{
    public partial class EvolutionTreeController : Node
    {
        [Signal]
        public delegate void EvolutionChangedEventHandler();

        [Signal]
        public delegate void ActionFailedEventHandler(string reason);

        [Export] public NodePath LairControllerPath { get; set; } = string.Empty;
        [Export] public NodePath MonsterRigPath { get; set; } = string.Empty;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private LairController? _lair;
        private MonsterSpriteAssembler? _rig;
        private CharacterCreationEngine? _creationEngine;
        private EvolutionRulesEngine? _evolutionEngine;

        private readonly Dictionary<string, MonsterFamilyDef> _families =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, OriginDef> _origins =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TraitDef> _traits =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, FlawDef> _flaws =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly List<EvolutionFormDef> _forms = new();

        public override void _Ready()
        {
            if (!string.IsNullOrEmpty(LairControllerPath))
                _lair = GetNodeOrNull<LairController>(LairControllerPath);

            if (!string.IsNullOrEmpty(MonsterRigPath))
                _rig = GetNodeOrNull<MonsterSpriteAssembler>(MonsterRigPath);

            LoadCatalogs();
        }

        public void BindReferences(LairController lair, MonsterSpriteAssembler? rig = null)
        {
            _lair = lair;
            _rig = rig;
        }

        public void LoadCatalogs()
        {
            _families.Clear();
            _origins.Clear();
            _traits.Clear();
            _flaws.Clear();
            _forms.Clear();

            foreach (MonsterFamilyDef fam in GameDataLoader.LoadFamilies($"{GameDataLoader.DataRoot}/Families"))
                _families[fam.FamilyId] = fam;

            foreach (OriginDef origin in LoadJsonList<OriginDef>($"{GameDataLoader.DataRoot}/origins.json"))
                _origins[origin.OriginId] = origin;

            foreach (TraitDef trait in LoadJsonList<TraitDef>($"{GameDataLoader.DataRoot}/traits.json"))
                _traits[trait.TraitId] = trait;

            foreach (FlawDef flaw in LoadJsonList<FlawDef>($"{GameDataLoader.DataRoot}/flaws.json"))
                _flaws[flaw.FlawId] = flaw;

            LoadEvolutionFiles(GameDataLoader.DataRoot);
            GenerateDefaultEvolutionForms();

            _creationEngine = new CharacterCreationEngine(
                _families.Values,
                _origins.Values,
                _traits.Values,
                _flaws.Values);

            _evolutionEngine = new EvolutionRulesEngine(
                _traits.Values,
                _flaws.Values,
                _creationEngine);
        }

        public Dictionary<string, int> GetCurrentTagCounts()
        {
            if (_evolutionEngine == null || _lair?.ActiveSave == null)
                return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            return _evolutionEngine.CountEvolutionTags(_lair.ActiveSave.Monster);
        }

        public List<EvolutionFormDef> GetFormsForActiveFamily()
        {
            if (_lair?.ActiveSave == null)
                return new List<EvolutionFormDef>();

            string familyId = _lair.ActiveSave.Monster.FamilyId;
            return _forms
                .Where(f => string.Equals(f.FamilyId, familyId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f.RequiredStage)
                .ThenBy(f => f.IsVariant)
                .ToList();
        }

        public Dictionary<string, List<EvolutionFormDef>> GetEvolutionPathsForActiveFamily()
        {
            return GetFormsForActiveFamily()
                .GroupBy(form => string.IsNullOrWhiteSpace(form.PathId) ? "custom" : form.PathId,
                    StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);
        }

        public bool CheckFormEligibility(string formId, out List<string> reasons)
        {
            reasons = new List<string>();
            if (_evolutionEngine == null || _lair?.ActiveSave == null)
            {
                reasons.Add("Evolution controller or active save is not initialized.");
                return false;
            }

            EvolutionFormDef? form = _forms.FirstOrDefault(
                f => string.Equals(f.FormId, formId, StringComparison.OrdinalIgnoreCase));
            if (form == null)
            {
                reasons.Add($"Unknown evolution form '{formId}'.");
                return false;
            }

            if (_families.TryGetValue(_lair.ActiveSave.Monster.FamilyId, out MonsterFamilyDef? family))
            {
                NormalizePurchasedTraitCount(_lair.ActiveSave, family);
                RestoreCurrentFormId(_lair.ActiveSave, family);
            }

            SyncStockpileIntoEvolutionMaterials(_lair.ActiveSave);
            return _evolutionEngine.CanEvolve(
                _lair.ActiveSave.Monster,
                _lair.ActiveSave.Evolution,
                form,
                out reasons);
        }

        public bool TryBuyTrait(string traitId, int epCost = 3)
        {
            if (_creationEngine == null || _lair?.ActiveSave == null)
            {
                EmitSignal(SignalName.ActionFailed, "No active monster loaded.");
                return false;
            }

            if (epCost < 0)
            {
                EmitSignal(SignalName.ActionFailed, "EP cost cannot be negative.");
                return false;
            }

            GameSaveData save = _lair.ActiveSave;
            CreatedMonster monster = save.Monster;
            if (_families.TryGetValue(monster.FamilyId, out MonsterFamilyDef? family))
                NormalizePurchasedTraitCount(save, family);

            if (!_traits.TryGetValue(traitId, out TraitDef? trait))
            {
                EmitSignal(SignalName.ActionFailed, $"Unknown trait '{traitId}'.");
                return false;
            }

            if (!trait.CanTakeMultipleTimes &&
                monster.TraitIds.Contains(trait.TraitId, StringComparer.OrdinalIgnoreCase))
            {
                EmitSignal(SignalName.ActionFailed, $"Trait '{trait.DisplayName}' may only be taken once.");
                return false;
            }

            if (trait.DisallowedSizes.Contains(save.CurrentSize))
            {
                EmitSignal(SignalName.ActionFailed,
                    $"Trait '{trait.DisplayName}' cannot be taken by {save.CurrentSize} creatures.");
                return false;
            }

            if (trait.DisallowedChassis.Contains(save.CurrentChassis))
            {
                EmitSignal(SignalName.ActionFailed,
                    $"Trait '{trait.DisplayName}' cannot be taken by {save.CurrentChassis} creatures.");
                return false;
            }

            foreach (string prereq in trait.PrerequisiteTraitIds)
            {
                if (!monster.TraitIds.Contains(prereq, StringComparer.OrdinalIgnoreCase))
                {
                    EmitSignal(SignalName.ActionFailed, $"Missing prerequisite trait '{prereq}'.");
                    return false;
                }
            }

            if (save.Evolution.EvolutionPoints < epCost)
            {
                EmitSignal(SignalName.ActionFailed,
                    $"Need {epCost} EP (have {save.Evolution.EvolutionPoints}).");
                return false;
            }

            save.Evolution.EvolutionPoints -= epCost;
            monster.TraitIds.Add(trait.TraitId);
            save.Evolution.TraitsPurchasedSinceCreation = Math.Max(0, save.Evolution.TraitsPurchasedSinceCreation) + 1;
            RecalculateMonsterStats(save);
            RefreshRig(save);
            _lair.SaveNow();

            EmitSignal(SignalName.EvolutionChanged);
            return true;
        }

        public bool TryEvolveToForm(string formId)
        {
            if (_evolutionEngine == null || _lair?.ActiveSave == null)
            {
                EmitSignal(SignalName.ActionFailed, "No active monster loaded.");
                return false;
            }

            GameSaveData save = _lair.ActiveSave;
            if (!_families.TryGetValue(save.Monster.FamilyId, out MonsterFamilyDef? family) ||
                !_origins.TryGetValue(save.Monster.OriginId, out OriginDef? origin))
            {
                EmitSignal(SignalName.ActionFailed, "Missing species or origin catalog entry.");
                return false;
            }

            EvolutionFormDef? form = _forms.FirstOrDefault(
                f => string.Equals(f.FormId, formId, StringComparison.OrdinalIgnoreCase));
            if (form == null)
            {
                EmitSignal(SignalName.ActionFailed, $"Unknown evolution form '{formId}'.");
                return false;
            }

            RestoreCurrentFormId(save, family);
            NormalizePurchasedTraitCount(save, family);

            // Copy lair stockpile into EvolutionProgress.Materials before checking gates
            SyncStockpileIntoEvolutionMaterials(save);

            if (!_evolutionEngine.TryEvolve(
                    save.Monster,
                    family,
                    origin,
                    save.Evolution,
                    form,
                    out List<string> errors))
            {
                EmitSignal(SignalName.ActionFailed, string.Join(" ", errors));
                return false;
            }

            // Deduct spent materials from the lair stockpile as well
            foreach (var mat in form.RequiredMaterials)
            {
                int current = _lair.GetResourceCount(mat.Key);
                save.Lair.Stockpile[mat.Key] = Math.Max(0, current - mat.Value);
            }

            save.CurrentSize = form.NewSize;
            save.CurrentChassis = form.NewChassis;

            RefreshRig(save);
            _lair.SaveNow();

            EmitSignal(SignalName.EvolutionChanged);
            return true;
        }

        private void RecalculateMonsterStats(GameSaveData save)
        {
            if (_creationEngine == null ||
                !_families.TryGetValue(save.Monster.FamilyId, out MonsterFamilyDef? family) ||
                !_origins.TryGetValue(save.Monster.OriginId, out OriginDef? origin))
            {
                return;
            }

            var snapshot = new MonsterFamilyDef
            {
                FamilyId = family.FamilyId,
                DisplayName = save.Evolution.CurrentFormName,
                CreatureType = family.CreatureType,
                Chassis = save.CurrentChassis,
                Size = save.CurrentSize,
                GroundSpeedFt = family.GroundSpeedFt
            };

            IEnumerable<TraitDef> activeTraits = save.Monster.TraitIds
                .Where(_traits.ContainsKey)
                .Select(id => _traits[id]);

            FlawDef activeFlaw = !string.IsNullOrEmpty(save.Monster.FlawId) &&
                                 _flaws.TryGetValue(save.Monster.FlawId, out FlawDef? flaw)
                ? flaw
                : new FlawDef();

            save.Monster.Stats = _creationEngine.CalculateDerivedStats(
                snapshot,
                save.Monster.FinalAttributes,
                origin,
                activeTraits,
                activeFlaw,
                save.Monster.ThreatBonus);
        }

        private static void NormalizePurchasedTraitCount(GameSaveData save, MonsterFamilyDef family)
        {
            if (save.Evolution.TraitsPurchasedSinceCreation >= 0)
                return;

            save.Evolution.TraitsPurchasedSinceCreation = Math.Max(
                0,
                save.Monster.TraitIds.Count - family.StartingTraitCount);
        }

        private void RefreshRig(GameSaveData save)
        {
            if (_rig == null || !_families.TryGetValue(save.Monster.FamilyId, out MonsterFamilyDef? family))
                return;

            _rig.ApplyMonster(save.Monster, family, save.CurrentSize, save.CurrentChassis, _lair?.BodyTint);
        }

        private static void SyncStockpileIntoEvolutionMaterials(GameSaveData save)
        {
            foreach (var kvp in save.Lair.Stockpile)
                save.Evolution.Materials[kvp.Key] = kvp.Value;
        }

        private void LoadEvolutionFiles(string dataFolder)
        {
            using var dir = DirAccess.Open(dataFolder);
            if (dir == null)
                return;

            dir.ListDirBegin();
            string fileName = dir.GetNext();
            while (!string.IsNullOrEmpty(fileName))
            {
                if (!dir.CurrentIsDir() &&
                    fileName.StartsWith("evolutions_", StringComparison.OrdinalIgnoreCase) &&
                    fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    string path = $"{dataFolder.TrimEnd('/')}/{fileName}";
                    _forms.AddRange(LoadJsonList<EvolutionFormDef>(path));
                }
                fileName = dir.GetNext();
            }
            dir.ListDirEnd();
        }

        private void GenerateDefaultEvolutionForms()
        {
            foreach (MonsterFamilyDef family in _families.Values)
            {
                if (_forms.Any(form => string.Equals(form.FamilyId, family.FamilyId, StringComparison.OrdinalIgnoreCase)))
                    continue;

                List<string> defaultPath = family.DefaultEvolutionPath
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (defaultPath.Count == 0)
                    defaultPath.Add(family.DisplayName);

                string pathId = $"{family.FamilyId}_default";
                string previousFormId = family.FamilyId;
                for (int index = 1; index < defaultPath.Count; index++)
                {
                    int requiredStage = index * 5;
                    string formId = CreateFormId(family.FamilyId, defaultPath[index]);
                    _forms.Add(CreateGeneratedForm(
                        family,
                        defaultPath[index],
                        formId,
                        pathId,
                        previousFormId,
                        requiredStage,
                        isVariant: false));
                    previousFormId = formId;
                }

                if (family.VariantEvolutions.Count == 0)
                    continue;

                int variantStep = Math.Max(1, defaultPath.Count - 1);
                int variantStage = variantStep * 5;
                string variantParentId = defaultPath.Count > 1
                    ? CreateFormId(family.FamilyId, defaultPath[^2])
                    : family.FamilyId;
                foreach (string variantName in family.VariantEvolutions
                             .Where(name => !string.IsNullOrWhiteSpace(name))
                             .Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    _forms.Add(CreateGeneratedForm(
                        family,
                        variantName,
                        CreateFormId(family.FamilyId, variantName),
                        $"{family.FamilyId}_{ToIdPart(variantName)}",
                        variantParentId,
                        variantStage,
                        isVariant: true));
                }
            }
        }

        private static EvolutionFormDef CreateGeneratedForm(
            MonsterFamilyDef family,
            string displayName,
            string formId,
            string pathId,
            string requiredPreviousFormId,
            int requiredStage,
            bool isVariant)
        {
            return new EvolutionFormDef
            {
                FormId = formId,
                DisplayName = displayName,
                FamilyId = family.FamilyId,
                PathId = pathId,
                RequiredPreviousFormId = requiredPreviousFormId,
                IsVariant = isVariant,
                RequiredStage = requiredStage,
                NewSize = family.Size,
                NewChassis = family.Chassis
            };
        }

        private static string CreateFormId(string familyId, string displayName) =>
            $"{familyId}:{ToIdPart(displayName)}";

        private static string ToIdPart(string value)
        {
            var chars = value.ToLowerInvariant()
                .Where(char.IsLetterOrDigit)
                .ToArray();
            return new string(chars);
        }

        private void RestoreCurrentFormId(GameSaveData save, MonsterFamilyDef family)
        {
            if (!string.IsNullOrWhiteSpace(save.Evolution.CurrentFormId))
                return;

            EvolutionFormDef? evolvedForm = _forms.FirstOrDefault(form =>
                string.Equals(form.FamilyId, family.FamilyId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(form.DisplayName, save.Evolution.CurrentFormName, StringComparison.OrdinalIgnoreCase));
            if (evolvedForm != null)
            {
                save.Evolution.CurrentFormId = evolvedForm.FormId;
                save.Evolution.CurrentPathId = evolvedForm.PathId;
            }
            else if (string.IsNullOrWhiteSpace(save.Evolution.CurrentFormName) ||
                     string.Equals(save.Evolution.CurrentFormName, family.DisplayName, StringComparison.OrdinalIgnoreCase) ||
                     (family.DefaultEvolutionPath.Count > 0 && string.Equals(
                         save.Evolution.CurrentFormName,
                         family.DefaultEvolutionPath[0],
                         StringComparison.OrdinalIgnoreCase)))
            {
                save.Evolution.CurrentFormId = family.FamilyId;
            }
            else
            {
                save.Evolution.CurrentFormId = $"unresolved:{save.Evolution.CurrentFormName}";
            }
        }

        private static List<T> LoadJsonList<T>(string filePath)
        {
            if (!FileAccess.FileExists(filePath))
                return new List<T>();

            using var file = FileAccess.Open(filePath, FileAccess.ModeFlags.Read);
            if (file == null)
                return new List<T>();

            return JsonSerializer.Deserialize<List<T>>(file.GetAsText(), JsonOptions) ?? new List<T>();
        }
    }
}

