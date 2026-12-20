// Assets/Scripts/App/CharacterCreationScreen.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
		private OptionButton _attributeModeOption = null!;
		private Label _pointBuyHelp = null!;
		private GridContainer _pointBuyAttributes = null!;
		private readonly Dictionary<MonsterAttribute, SpinBox> _attributeInputs = new();
		private OptionButton _originOption = null!;
		private OptionButton _originBonusOption = null!;
		private Label _traitsHeader = null!;
		private VBoxContainer _traitsList = null!;
		private OptionButton _flawOption = null!;
		private Label _flawSummary = null!;
		private Label _skillsHeader = null!;
		private GridContainer _skillsList = null!;
		private OptionButton _coreOption = null!;
		private OptionButton _lairOption = null!;
		private Label _errorLabel = null!;
		private Button _createButton = null!;

		private readonly List<MonsterFamilyDef> _species = new();
		private readonly List<OriginDef> _origins = new();
		private readonly List<FlawDef> _flaws = new();
		private readonly Dictionary<string, CheckBox> _traitChecks = new(StringComparer.OrdinalIgnoreCase);
		private readonly Dictionary<string, CheckBox> _skillChecks = new(StringComparer.OrdinalIgnoreCase);
		private static readonly string[] CoreAppearances =
		{
			"Crimson crystal", "Black pearl", "Living amber", "Bone sphere", "Floating flame"
		};
		private static readonly (string Label, string Description)[] LairOptions =
		{
			("Ruined Watchtower Burrow", "Abandoned burrow beneath a ruined watchtower"),
			("Ancient Root Hollow", "A hollow chamber hidden beneath the roots of an old forest"),
			("High Crag Den", "A sheltered lair carved into a mountain crag"),
			("Tideworn Grotto", "A sea cave reached through a narrow break in the shore"),
			("Understreet Nest", "A hidden nest beneath the alleys and streets of a city"),
			("Fallen Keep Vault", "A sealed chamber beneath a ruined fortress"),
			("Fissure Deep", "A deep cavern behind a narrow stone fissure"),
			("Reedbound Hollow", "A raised den concealed among swamp reeds")
		};

		public override void _Ready()
		{
			_creation = GetNode<CreationController>(CreationControllerPath);

			Node content = GetNode("Margin/Scroll/PageCard/Content");
			_nameEdit = FindPart<LineEdit>(content, "NameEdit");
			_speciesOption = FindPart<OptionButton>(content, "SpeciesOption");
			_speciesSummary = FindPart<Label>(content, "SpeciesSummaryLabel");
			_arrayPresetOption = FindPart<OptionButton>(content, "ArrayPresetOption");
			_attributeModeOption = FindPart<OptionButton>(content, "AttributeModeOption");
			_pointBuyHelp = FindPart<Label>(content, "PointBuyHelpLabel");
			_pointBuyAttributes = FindPart<GridContainer>(content, "PointBuyAttributes");
			_originOption = FindPart<OptionButton>(content, "OriginOption");
			_originBonusOption = FindPart<OptionButton>(content, "OriginBonusOption");
			_traitsHeader = FindPart<Label>(content, "TraitsHeader");
			_traitsList = FindPart<VBoxContainer>(content, "TraitsList");
			_flawOption = FindPart<OptionButton>(content, "FlawOption");
			_flawSummary = FindPart<Label>(content, "FlawSummaryLabel");
			_skillsHeader = FindPart<Label>(content, "SkillsHeader");
			_skillsList = FindPart<GridContainer>(content, "SkillsList");
			_coreOption = FindPart<OptionButton>(content, "CoreOption");
			_lairOption = FindPart<OptionButton>(content, "LairOption");
			_errorLabel = FindPart<Label>(content, "ErrorLabel");
			_createButton = FindPart<Button>(content, "CreateButton");

			PopulateControls();
			WireEvents();
			SyncFromDraft();
		}

		private static T FindPart<T>(Node root, string name) where T : Node
		{
			Node? node = root.FindChild(name, recursive: true, owned: false);
			return node as T ?? throw new InvalidOperationException($"Character creation scene is missing {typeof(T).Name} '{name}'.");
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

			_attributeModeOption.Clear();
			_attributeModeOption.AddItem("Predator Array (4, 3, 3, 2, 2, 1)");
			_attributeModeOption.AddItem("Point Buy (15 points)");
			BuildPointBuyInputs();

			_origins.Clear();
			_origins.AddRange(_creation.GetAvailableOrigins().OrderBy(o => o.DisplayName));
			_originOption.Clear();
			foreach (OriginDef origin in _origins)
				_originOption.AddItem($"{origin.DisplayName} (+1 {origin.SkillBonusName})");

			_coreOption.Clear();
			foreach (string appearance in CoreAppearances)
				_coreOption.AddItem(appearance);
			_lairOption.Clear();
			foreach (var (label, _) in LairOptions)
				_lairOption.AddItem(label);
			_coreOption.Select(0);
			_lairOption.Select(0);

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
				var row = new HBoxContainer
				{
					SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
				};
				var box = new CheckBox
				{
					Text = trait.DisplayName,
					CustomMinimumSize = new Vector2(190, 56)
				};
				var details = new Label
				{
					Text = WrapText($"{trait.Category} — {trait.EffectSummary}", 38),
					AutowrapMode = TextServer.AutowrapMode.WordSmart,
					SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
					CustomMinimumSize = new Vector2(0, 84)
				};
				string id = trait.TraitId;
				box.Toggled += _ =>
				{
					_creation.ToggleTrait(id);
					SyncFromDraft();
				};
				row.AddChild(box);
				row.AddChild(details);
				_traitsList.AddChild(row);
				_traitChecks[id] = box;
			}

			_flaws.Clear();
			_flaws.AddRange(_creation.GetAvailableFlaws().OrderBy(f => f.DisplayName));
			_flawOption.Clear();
			foreach (FlawDef flaw in _flaws)
				_flawOption.AddItem($"[{flaw.Category}] {flaw.DisplayName}");

			foreach (Node child in _skillsList.GetChildren())
				child.QueueFree();
			_skillChecks.Clear();
			foreach (string skill in CharacterCreationEngine.ValidSkills.OrderBy(s => s))
			{
				var box = new CheckBox
				{
					Text = skill,
					CustomMinimumSize = new Vector2(0, 52),
					SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
				};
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
			{
				_creation.SelectFlaw(_flaws[0].FlawId);
				UpdateFlawSummary(0);
			}
			UpdateCoreAndLairDraft();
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

			_attributeModeOption.ItemSelected += index =>
			{
				bool pointBuy = index == 1;
				_arrayPresetOption.Visible = !pointBuy;
				_pointBuyHelp.Visible = pointBuy;
				_pointBuyAttributes.Visible = pointBuy;
				ApplyAttributeAllocation(pointBuy);
			};

			_originOption.ItemSelected += index => ApplySelectedOrigin((int)index);
			_originBonusOption.ItemSelected += _ => ApplySelectedOrigin(_originOption.Selected);

			_flawOption.ItemSelected += index =>
			{
				if (index >= 0 && index < _flaws.Count)
				{
					UpdateFlawSummary((int)index);
					_creation.SelectFlaw(_flaws[(int)index].FlawId);
				}
			};

			_coreOption.ItemSelected += _ => UpdateCoreAndLairDraft();
			_lairOption.ItemSelected += _ => UpdateCoreAndLairDraft();

			_createButton.Pressed += () =>
			{
				_errorLabel.Text = string.Empty;
				_creation.SetMonsterName(_nameEdit.Text);
				UpdateCoreAndLairDraft();
				_creation.TryFinalizeCreation(out _, out _);
			};

			_creation.ValidationFailed += errors => _errorLabel.Text = errors;
			_creation.MonsterCreated += (name, familyId) =>
			{
				_errorLabel.Text = string.Empty;
				Visible = false;
			};
		}

		private void UpdateCoreAndLairDraft()
		{
			if (_coreOption.Selected < 0 || _coreOption.Selected >= CoreAppearances.Length ||
				_lairOption.Selected < 0 || _lairOption.Selected >= LairOptions.Length)
				return;
			_creation.SetCoreAndLair(CoreAppearances[_coreOption.Selected], LairOptions[_lairOption.Selected].Description);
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

		private void UpdateFlawSummary(int index)
		{
			if (index >= 0 && index < _flaws.Count)
				_flawSummary.Text = _flaws[index].EffectSummary;
		}

		private void BuildPointBuyInputs()
		{
			_attributeInputs.Clear();
			foreach (MonsterAttribute attribute in Enum.GetValues<MonsterAttribute>())
			{
				_pointBuyAttributes.AddChild(new Label { Text = attribute.ToString() });
				var input = new SpinBox
				{
					MinValue = 1,
					MaxValue = 4,
					Step = 1,
					Rounded = true,
					Value = attribute switch
					{
						MonsterAttribute.MIG => 4,
						MonsterAttribute.AGI => 3,
						MonsterAttribute.VIT => 3,
						MonsterAttribute.INS => 2,
						MonsterAttribute.ESS => 2,
						_ => 1
					}
				};
				input.ValueChanged += _ => ApplyAttributeAllocation(true);
				_pointBuyAttributes.AddChild(input);
				_attributeInputs[attribute] = input;
			}
		}

		private void ApplyAttributeAllocation(bool pointBuy)
		{
			int Value(MonsterAttribute attribute) => (int)_attributeInputs[attribute].Value;
			_creation.SetAttributeAllocation(pointBuy,
				Value(MonsterAttribute.MIG), Value(MonsterAttribute.AGI),
				Value(MonsterAttribute.VIT), Value(MonsterAttribute.INS),
				Value(MonsterAttribute.ESS), Value(MonsterAttribute.DOM));
		}

		private void UpdateSpeciesSummary(MonsterFamilyDef fam)
		{
			_speciesSummary.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			_speciesSummary.CustomMinimumSize = new Vector2(0, 210);
			string defaultPath = WrapText(string.Join(" > ", fam.DefaultEvolutionPath), 38);
			string variantPath = WrapText(string.Join(", ", fam.VariantEvolutions), 38);
			string attack = WrapText(
				$"Attack: {fam.NaturalAttack.Name} ({fam.NaturalAttack.DamageCategory} vs {fam.NaturalAttack.TargetDefense})",
				38);
			_speciesSummary.Text =
				$"{WrapText(fam.SpeciesConcept, 38)}\n" +
				$"Chassis: {fam.Chassis} | Size: {fam.Size} | Speed: {fam.GroundSpeedFt} ft\n" +
				$"{attack}\n" +
				$"Seed Module: {fam.SeedModule.Name} | Cover Tier: {fam.MundaneCover.BaseCoverTier}\n" +
				$"Evolution: {defaultPath}\n" +
				$"Alternate forms: {variantPath}";
		}

		private static string WrapText(string value, int maxCharacters)
		{
			var result = new StringBuilder();
			int lineLength = 0;
			foreach (string word in value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
			{
				if (lineLength > 0 && lineLength + word.Length + 1 > maxCharacters)
				{
					result.Append('\n');
					lineLength = 0;
				}
				else if (lineLength > 0)
				{
					result.Append(' ');
					lineLength++;
				}

				result.Append(word);
				lineLength += word.Length;
			}
			return result.ToString();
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
