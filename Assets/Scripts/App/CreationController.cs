// Assets/Scripts/App/CreationController.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public partial class CreationController : Node
    {
        [Signal]
        public delegate void DraftChangedEventHandler();

        [Signal]
        public delegate void MonsterCreatedEventHandler(string monsterName, string familyId);

        [Signal]
        public delegate void ValidationFailedEventHandler(string combinedErrors);

        [Export] public NodePath LairControllerPath { get; set; } = string.Empty;
        [Export] public NodePath MonsterRigPath { get; set; } = string.Empty;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private LairController? _lair;
        private MonsterSpriteAssembler? _rig;
        private CharacterCreationEngine? _engine;

        private readonly Dictionary<string, MonsterFamilyDef> _families =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, OriginDef> _origins =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TraitDef> _traits =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, FlawDef> _flaws =
            new(StringComparer.OrdinalIgnoreCase);

        public MonsterCreationRequest Draft { get; private set; } = CreateDefaultDraft();
        public Color? SelectedBodyTint { get; set; }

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

            foreach (MonsterFamilyDef fam in GameDataLoader.LoadFamilies($"{GameDataLoader.DataRoot}/Families"))
                _families[fam.FamilyId] = fam;

            foreach (OriginDef origin in LoadJsonList<OriginDef>($"{GameDataLoader.DataRoot}/origins.json"))
                _origins[origin.OriginId] = origin;

            foreach (TraitDef trait in LoadJsonList<TraitDef>($"{GameDataLoader.DataRoot}/traits.json"))
                _traits[trait.TraitId] = trait;

            foreach (FlawDef flaw in LoadJsonList<FlawDef>($"{GameDataLoader.DataRoot}/flaws.json"))
                _flaws[flaw.FlawId] = flaw;

            _engine = new CharacterCreationEngine(
                _families.Values,
                _origins.Values,
                _traits.Values,
                _flaws.Values);
        }

        public IReadOnlyCollection<MonsterFamilyDef> GetAvailableSpecies() => _families.Values;
        public IReadOnlyCollection<OriginDef> GetAvailableOrigins() => _origins.Values;
        public IReadOnlyCollection<TraitDef> GetAvailableTraits() => _traits.Values;
        public IReadOnlyCollection<FlawDef> GetAvailableFlaws() => _flaws.Values;

        public void ResetDraft()
        {
            Draft = CreateDefaultDraft();
            SelectedBodyTint = null;
            EmitSignal(SignalName.DraftChanged);
        }

        public void SetMonsterName(string monsterName)
        {
            Draft.Name = monsterName;
            EmitSignal(SignalName.DraftChanged);
        }


        public void SelectSpecies(string familyId)
        {
            Draft.FamilyId = familyId;
            EmitSignal(SignalName.DraftChanged);
        }

        public void SetPredatorArray(int mig, int agi, int vit, int ins, int ess, int dom)
        {
            Draft.BasePredatorArray = new AttributeBlock
            {
                MIG = mig,
                AGI = agi,
                VIT = vit,
                INS = ins,
                ESS = ess,
                DOM = dom
            };
            EmitSignal(SignalName.DraftChanged);
        }

        public void SetAttributeAllocation(bool usePointBuy, int mig, int agi, int vit, int ins, int ess, int dom)
        {
            Draft.UsePointBuy = usePointBuy;
            Draft.BasePredatorArray = new AttributeBlock
            {
                MIG = mig, AGI = agi, VIT = vit, INS = ins, ESS = ess, DOM = dom
            };
            EmitSignal(SignalName.DraftChanged);
        }

        public void SelectOrigin(string originId, MonsterAttribute? bonusAttribute = null)
        {
            Draft.OriginId = originId;
            Draft.OriginBonusAttribute = bonusAttribute;
            EmitSignal(SignalName.DraftChanged);
        }

        public void ToggleTrait(string traitId)
        {
            int existingIndex = Draft.TraitIds.FindIndex(
                id => string.Equals(id, traitId, StringComparison.OrdinalIgnoreCase));

            if (existingIndex >= 0)
            {
                Draft.TraitIds.RemoveAt(existingIndex);
            }
            else if (Draft.TraitIds.Count < 3)
            {
                Draft.TraitIds.Add(traitId);
            }

            EmitSignal(SignalName.DraftChanged);
        }

        public void SelectFlaw(string flawId)
        {
            Draft.FlawId = flawId;
            EmitSignal(SignalName.DraftChanged);
        }

        public void ToggleTrainedSkill(string skillName)
        {
            int existingIndex = Draft.TrainedSkillPicks.FindIndex(
                s => string.Equals(s, skillName, StringComparison.OrdinalIgnoreCase));

            if (existingIndex >= 0)
            {
                Draft.TrainedSkillPicks.RemoveAt(existingIndex);
            }
            else if (Draft.TrainedSkillPicks.Count < 5)
            {
                Draft.TrainedSkillPicks.Add(skillName);
            }

            EmitSignal(SignalName.DraftChanged);
        }

        public void SetCoreAndLair(string coreAppearance, string lairDescription)
        {
            Draft.CoreAppearance = coreAppearance;
            Draft.LairDescription = lairDescription;
            EmitSignal(SignalName.DraftChanged);
        }

        public bool TryFinalizeCreation(out CreatedMonster? created, out List<string> errors)
        {
            created = null;
            errors = new List<string>();

            if (_engine == null)
            {
                errors.Add("Creation engine is not initialized.");
                EmitSignal(SignalName.ValidationFailed, errors[0]);
                return false;
            }

            if (!_engine.TryCreateMonster(Draft, out created, out errors) || created == null)
            {
                EmitSignal(SignalName.ValidationFailed, string.Join("\n", errors));
                return false;
            }

            if (_families.TryGetValue(created.FamilyId, out MonsterFamilyDef? family))
            {
                _lair?.InitializeNewLair(created, family, SelectedBodyTint, saveImmediately: true);
                _rig?.ApplyMonster(created, family, family.Size, family.Chassis, SelectedBodyTint);
            }

            EmitSignal(SignalName.MonsterCreated, created.Name, created.FamilyId);
            return true;
        }

        private static MonsterCreationRequest CreateDefaultDraft() => new()
        {
            BasePredatorArray = new AttributeBlock
            {
                MIG = 4,
                AGI = 3,
                VIT = 3,
                INS = 2,
                ESS = 2,
                DOM = 1
            }
        };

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

