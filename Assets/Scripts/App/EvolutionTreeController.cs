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

            foreach (MonsterFamilyDef fam in GameDataLoader.LoadFamilies("res://Data/Families"))
                _families[fam.FamilyId] = fam;

            foreach (OriginDef origin in LoadJsonList<OriginDef>("res://Data/origins.json"))
                _origins[origin.OriginId] = origin;

            foreach (TraitDef trait in LoadJsonList<TraitDef>("res://Data/traits.json"))
                _traits[trait.TraitId] = trait;

            foreach (FlawDef flaw in LoadJsonList<FlawDef>("res://Data/flaws.json"))
                _flaws[flaw.FlawId] = flaw;

            LoadEvolutionFiles("res://Data");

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

