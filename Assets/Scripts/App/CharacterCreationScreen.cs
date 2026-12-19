// Assets/Scripts/App/CharacterCreationScreen.cs
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
	public partial class CharacterCreationScreen : Control
	{
		[Export] public NodePath CreationControllerPath { get; set; } = "../../CreationController";

		private static readonly (string Label, int[] Values)[] ArrayPresets =
		{
			("Balanced (4, 3, 3, 2, 2, 1)", new[] { 4, 3, 3, 2, 2, 1 }),
			("Stalker / Scout (1, 4, 2, 3, 2, 3)", new[] { 1, 4, 2, 3, 2, 3 }),
			("Brute / Tank (4, 2, 3, 2, 1, 3)", new[] { 4, 2, 3, 2, 1, 3 }),
			("Essence / Mystic (1, 2, 2, 3, 4, 3)", new[] { 1, 2, 2, 3, 4, 3 }),
			("Alpha / Leader (3, 2, 3, 2, 1, 4)", new[] { 3, 2, 3, 2, 1, 4 })
		};

		private CreationController _creation = null!;
		private LineEdit _nameEdit = null!;
		private OptionButton _speciesOption = null!;
		private Label _speciesSummary = null!;
		private OptionButton _arrayPresetOption = null!;
		private OptionButton _originOption = null!;
		private OptionButton _originBonusOption = null!;
		private Label _traitsHeader = null!;
		private VBoxContainer _traitsList = null!;
		private OptionButton _flawOption = null!;
		private Label _skillsHeader = null!;
		private GridContainer _skillsList = null!;
		private LineEdit _coreEdit = null!;
		private LineEdit _lairEdit = null!;
		private Label _errorLabel = null!;
		private Button _createButton = null!;

		private readonly List<MonsterFamilyDef> _species = new();
		private readonly List<OriginDef> _origins = new();
		private readonly List<FlawDef> _flaws = new();
		private readonly Dictionary<string, CheckBox> _traitChecks = new(StringComparer.OrdinalIgnoreCase);
		private readonly Dictionary<string, CheckBox> _skillChecks = new(StringComparer.OrdinalIgnoreCase);

		public override void _Ready()
		{
			_creation = GetNode<CreationController>(CreationControllerPath);

			Node content = GetNode("Margin/Scroll/Content");
			_nameEdit = content.GetNode<LineEdit>("NameEdit");
			_speciesOption = content.GetNode<OptionButton>("SpeciesOption");
			_speciesSummary = content.GetNode<Label>("SpeciesSummaryLabel");
			_arrayPresetOption = content.GetNode<OptionButton>("ArrayPresetOption");
			_originOption = content.GetNode<OptionButton>("OriginOption");
			_originBonusOption = content.GetNode<OptionButton>("OriginBonusOption");
			_traitsHeader = content.GetNode<Label>("TraitsHeader");
			_traitsList = content.GetNode<VBoxContainer>("TraitsList");
			_flawOption = content.GetNode<OptionButton>("FlawOption");
			_skillsHeader = content.GetNode<Label>("SkillsHeader");
			_skillsList = content.GetNode<GridContainer>("SkillsList");
			_coreEdit = content.GetNode<LineEdit>("CoreEdit");
			_lairEdit = content.GetNode<LineEdit>("LairEdit");
			_errorLabel = content.GetNode<Label>("ErrorLabel");
			_createButton = content.GetNode<Button>("CreateButton");

			PopulateControls();
			WireEvents();
			SyncFromDraft();
		}

		private void PopulateControls()
		{
			_species.Clear();
			_species.AddRange(_creation.GetAvailableSpecies().OrderBy(s => s.DisplayName));
			_speciesOption.Clear();
			foreach (MonsterFamilyDef fam in _species)
				_speciesOption.AddItem($"{fam.DisplayName} ({fam.CreatureType})");

			_arrayPresetOption.Clear();
			foreach (var preset in ArrayPresets)
				_arrayPresetOption.AddItem(preset.Label);

			_origins.Clear();
			_origins.AddRange(_creation.GetAvailableOrigins().OrderBy(o => o.DisplayName));
			_originOption.Clear();
			foreach (OriginDef origin in _origins)
				_originOption.AddItem($"{origin.DisplayName} (+1 {origin.SkillBonusName})");

			_originBonusOption.Clear();
			foreach (MonsterAttribute attr in Enum.GetValues<MonsterAttribute>())
				_originBonusOption.AddItem($"Bonus +1 {attr}");

			foreach (Node child in _traitsList.GetChildren())
				child.QueueFree();
			_traitChecks.Clear();
			foreach (TraitDef trait in _creation.GetAvailableTraits()
						 .OrderBy(t => t.Category)
						 .ThenBy(t => t.DisplayName))
			{
				var box = new CheckBox
				{
					Text = $"[{trait.Category}] {trait.DisplayName} — {trait.EffectSummary}",
					AutowrapMode = TextServer.AutowrapMode.WordSmart
				};
				string id = trait.TraitId;
				box.Toggled += _ =>
				{
					_creation.ToggleTrait(id);
					SyncFromDraft();
				};
				_traitsList.AddChild(box);
				_traitChecks[id] = box;
			}

			_flaws.Clear();
			_flaws.AddRange(_creation.GetAvailableFlaws().OrderBy(f => f.DisplayName));
			_flawOption.Clear();
			foreach (FlawDef flaw in _flaws)
				_flawOption.AddItem($"[{flaw.Category}] {flaw.DisplayName} — {flaw.EffectSummary}");

			foreach (Node child in _skillsList.GetChildren())
				child.QueueFree();
			_skillChecks.Clear();
			foreach (string skill in CharacterCreationEngine.ValidSkills.OrderBy(s => s))
			{
				var box = new CheckBox { Text = skill };
				string captured = skill;
				box.Toggled += _ =>
				{
					_creation.ToggleTrainedSkill(captured);
					SyncFromDraft();
				};
				_skillsList.AddChild(box);
				_skillChecks[captured] = box;
			}

			if (_species.Count > 0)
				_creation.SelectSpecies(_species[0].FamilyId);
			if (_origins.Count > 0)
				ApplySelectedOrigin(0);
			if (_flaws.Count > 0)
				_creation.SelectFlaw(_flaws[0].FlawId);
		}

		private void WireEvents()
		{
			_nameEdit.TextChanged += text => _creation.SetMonsterName(text);

			_speciesOption.ItemSelected += index =>
			{
				if (index >= 0 && index < _species.Count)
				{
					_creation.SelectSpecies(_species[(int)index].FamilyId);
					UpdateSpeciesSummary(_species[(int)index]);
				}
			};

			_arrayPresetOption.ItemSelected += index =>
			{
				int[] v = ArrayPresets[(int)index].Values;
				_creation.SetPredatorArray(v[0], v[1], v[2], v[3], v[4], v[5]);
			};

			_originOption.ItemSelected += index => ApplySelectedOrigin((int)index);
			_originBonusOption.ItemSelected += _ => ApplySelectedOrigin(_originOption.Selected);

			_flawOption.ItemSelected += index =>
			{
				if (index >= 0 && index < _flaws.Count)
					_creation.SelectFlaw(_flaws[(int)index].FlawId);
			};

			_coreEdit.TextChanged += _ => _creation.SetCoreAndLair(_coreEdit.Text, _lairEdit.Text);
			_lairEdit.TextChanged += _ => _creation.SetCoreAndLair(_coreEdit.Text, _lairEdit.Text);

			_createButton.Pressed += () =>
			{
				_errorLabel.Text = string.Empty;
				_creation.SetMonsterName(_nameEdit.Text);
				_creation.SetCoreAndLair(_coreEdit.Text, _lairEdit.Text);
				_creation.TryFinalizeCreation(out _, out _);
			};

			_creation.ValidationFailed += errors => _errorLabel.Text = errors;
			_creation.MonsterCreated += (name, familyId) =>
			{
				_errorLabel.Text = string.Empty;
				Visible = false;
			};
		}

		private void ApplySelectedOrigin(int index)
		{
			if (index < 0 || index >= _origins.Count)
				return;

			OriginDef origin = _origins[index];
			_originBonusOption.Visible = origin.GrantsBonusAttributePoint;
			MonsterAttribute? bonusAttr = origin.GrantsBonusAttributePoint
				? (MonsterAttribute)_originBonusOption.Selected
				: null;
			_creation.SelectOrigin(origin.OriginId, bonusAttr);
		}

		private void UpdateSpeciesSummary(MonsterFamilyDef fam)
		{
			_speciesSummary.Text =
				$"Chassis: {fam.Chassis} | Size: {fam.Size} | Speed: {fam.GroundSpeedFt} ft\n" +
				$"Attack: {fam.NaturalAttack.Name} ({fam.NaturalAttack.DamageCategory} vs {fam.NaturalAttack.TargetDefense})\n" +
				$"Seed Module: {fam.SeedModule.Name} | Cover Tier: {fam.MundaneCover.BaseCoverTier}";
		}

		private void SyncFromDraft()
		{
			int traitCount = _creation.Draft.TraitIds.Count;
			_traitsHeader.Text = $"Step 5: Choose 3 Traits ({traitCount}/3)";
			foreach (var kvp in _traitChecks)
			{
				bool picked = _creation.Draft.TraitIds.Contains(kvp.Key, StringComparer.OrdinalIgnoreCase);
				kvp.Value.SetPressedNoSignal(picked);
				kvp.Value.Disabled = !picked && traitCount >= 3;
			}

			int skillCount = _creation.Draft.TrainedSkillPicks.Count;
			_skillsHeader.Text = $"Step 7: Choose 5 Trained Skills ({skillCount}/5)";
			foreach (var kvp in _skillChecks)
			{
				bool picked = _creation.Draft.TrainedSkillPicks.Contains(kvp.Key, StringComparer.OrdinalIgnoreCase);
				kvp.Value.SetPressedNoSignal(picked);
				kvp.Value.Disabled = !picked && skillCount >= 5;
			}
			if (_speciesOption.Selected >= 0 && _speciesOption.Selected < _species.Count)
				UpdateSpeciesSummary(_species[_speciesOption.Selected]);
		}
	}
}
