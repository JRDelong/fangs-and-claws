// Assets/Scripts/App/GameHudBinder.cs
using Godot;
using PortalMonster.Core;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace PortalMonster.App
{
    public partial class GameHudBinder : Control
    {
        [Export] public NodePath CreationPath { get; set; } = "../../CreationController";
        [Export] public NodePath LairPath { get; set; } = "../../LairController";
        [Export] public NodePath PortalPath { get; set; } = "../../PortalMissionController";
        [Export] public NodePath EvolutionPath { get; set; } = "../../EvolutionTreeController";
        [Export] public NodePath StatusLabelPath { get; set; } = "Margin/Scroll/PageCard/DashboardContent/StatusLabel";
        [Export] public NodePath SpellBuilderPath { get; set; } = "../SpellBuilderPanel";
        [Export] public NodePath TerritoryMapPath { get; set; } = "../TerritoryMapPanel";
        [Export] public NodePath LairScreenPath { get; set; } = "../LairScreen";
        [Export] public NodePath MainMenuPath { get; set; } = "../MainMenu";
        [Export] public NodePath HumanWorldPath { get; set; } = "../HumanWorldScreen";

        private CreationController _creation = null!;
        private LairController _lair = null!;
        private PortalMissionController _portal = null!;
        private EvolutionTreeController _evolution = null!;
        private Label _status = null!;
        private Label _threatLabel = null!;
        private ProgressBar _threatProgress = null!;
        private OptionButton _nationOption = null!;
        private VBoxContainer _dashboardContent = null!;
        private SpellBuilderPanel _spellBuilder = null!;
        private TerritoryMapPanel _territoryMap = null!;
        private LairScreen _lairScreen = null!;
        private Control _creationScreen = null!;
        private TextureRect _profileImage = null!;
        private Label _profileName = null!;
        private Label _profileStage = null!;
        private MainMenuController _mainMenu = null!;
        private HumanWorldScreen _humanWorld = null!;
        private Control _mainBackdrop = null!;
        private Control _dashboardMargin = null!;
        private bool _gameplayActive;

        public override void _Ready()
        {
            Visible = false;
            _creation = GetNode<CreationController>(CreationPath);
            _lair = GetNode<LairController>(LairPath);
            _portal = GetNode<PortalMissionController>(PortalPath);
            _evolution = GetNode<EvolutionTreeController>(EvolutionPath);
            _status = GetNode<Label>(StatusLabelPath);
            _threatLabel = GetNode<Label>("Margin/Scroll/PageCard/DashboardContent/ThreatLabel");
            _threatProgress = GetNode<ProgressBar>("Margin/Scroll/PageCard/DashboardContent/ThreatProgressBar");
            _nationOption = GetNode<OptionButton>("Margin/Scroll/PageCard/DashboardContent/NationOption");
            foreach (NationDef nation in _portal.GetNations().OrderBy(item => item.DisplayName))
            {
                _nationOption.AddItem(nation.DisplayName);
                _nationOption.SetItemMetadata(_nationOption.ItemCount - 1, nation.NationId);
            }
            _dashboardContent = GetNode<VBoxContainer>("Margin/Scroll/PageCard/DashboardContent");
            _spellBuilder = GetNode<SpellBuilderPanel>(SpellBuilderPath);
            _territoryMap = GetNode<TerritoryMapPanel>(TerritoryMapPath);
            _lairScreen = GetNode<LairScreen>(LairScreenPath);
            _mainMenu = GetNode<MainMenuController>(MainMenuPath);
            _profileImage = GetNode<TextureRect>("ProfileBanner/ProfileContent/ProfileImage");
            _profileName = GetNode<Label>("ProfileBanner/ProfileContent/ProfileText/ProfileName");
            _profileStage = GetNode<Label>("ProfileBanner/ProfileContent/ProfileText/ProfileStage");
            _humanWorld = GetNode<HumanWorldScreen>(HumanWorldPath);
            _mainBackdrop = GetNode<Control>("Backdrop");
            _dashboardMargin = GetNode<Control>("Margin");
            _lair.LairChanged += HandleLairChanged;
            _creationScreen = GetNode<Control>("../Control");
            RefreshProfileBanner();

            _creation.MonsterCreated += (name, familyId) =>
            {
                Visible = true;
                _status.Text = $"Created {name} ({familyId})";
                RefreshProfileBanner();
                RefreshEvolutionChoices();
                _lair.SetCurrentLocation(GameLocation.Lair);
                ShowCurrentLocation();
            };
            _creation.ValidationFailed += errors =>
                _status.Text = errors;
            _portal.MissionCompleted += (missionId, ep, log) =>
                _status.Text = $"{missionId}: +{ep} EP\n{log}";
            _evolution.EvolutionChanged += () =>
            {
                _status.Text = "Evolution updated.";
                RefreshEvolutionChoices();
            };
            _evolution.ActionFailed += reason => _status.Text = reason;
            RefreshThreatStatus();

            if (_lair.HasLoadedLair)
            {
                _creationScreen.Visible = false;
                _status.Text = $"Welcome back, {_lair.ActiveSave!.Monster.Name}.";
                RefreshEvolutionChoices();
            }
        }

        public void ResumeCurrentLocation()
        {
            if (!_lair.HasLoadedLair)
                return;
            Visible = true;
            ShowCurrentLocation();
        }

        public void ShowCurrentLocation()
        {
            if (_lair.ActiveSave == null)
                return;

            _gameplayActive = true;
            Visible = true;
            _mainBackdrop.Visible = false;
            _dashboardMargin.Visible = false;
            _territoryMap.Visible = false;
            _lairScreen.Visible = false;
            _humanWorld.Visible = false;

            switch (_lair.ActiveSave.CurrentLocation)
            {
                case GameLocation.Territory:
                    _territoryMap.Open();
                    break;
                case GameLocation.HumanWorld:
                    _humanWorld.Open();
                    break;
                default:
                    _lairScreen.Open();
                    break;
            }
        }

        private void HandleLairChanged()
        {
            RefreshThreatStatus();
            if (_gameplayActive)
                ShowCurrentLocation();
        }

        public void OnRunAlleyMissionPressed() =>
            _portal.DispatchMission("alley_scavenge", nationId: _nationOption.GetItemMetadata(_nationOption.Selected).AsString());

        public void OnQuietTurnPressed()
        {
            ThreatTierResolution threat = _lair.AdvanceQuietTurn();
            _status.Text = $"Quiet turn passed. World threat: Tier {threat.Tier.Tier} {threat.Tier.Label}.";
        }

        public void OnOpenSettingsPressed() => _mainMenu.OpenGameplaySettings();

        public void OnOpenSpellBuilderPressed() => _spellBuilder.Open();

        public void OnOpenTerritoryMapPressed() => _lair.SetCurrentLocation(GameLocation.Territory);

        public void OnOpenLairScreenPressed() => _lair.SetCurrentLocation(GameLocation.Lair);

        private void RefreshThreatStatus()
        {
            RefreshProfileBanner();
            ThreatTierResolution threat = _lair.GetThreatStatus();
            _threatLabel.Text = $"WORLD THREAT · TIER {threat.Tier.Tier} {threat.Tier.Label} · {threat.Tier.WorldStage} · {(threat.Tier.ManaAwakened ? "MANA AWAKENED" : "PRE-AWAKENING")}\nScore {_lair.ActiveSave?.WorldThreat.ThreatScore ?? 0} · {threat.PointsToNextTier} to next tier";
            _threatProgress.Value = threat.Progress01 * 100.0;
        }

        private void RefreshProfileBanner()
        {
            GameSaveData? save = _lair.ActiveSave;
            if (save == null)
            {
                _profileName.Text = "No Monster Created";
                _profileStage.Text = "Create a monster to begin";
                _profileImage.Texture = GD.Load<Texture2D>("res://Assets/UI/monster_profile_placeholder.svg");
                return;
            }

            _profileName.Text = save.Monster.Name;
            _profileStage.Text = $"{save.Monster.FamilyId}  ·  Evolution Stage {save.Monster.EvolutionStage}";
            string familyId = save.Monster.FamilyId.ToLowerInvariant();
            string bodyPath = $"res://Art/Monsters/Bodies/{familyId}.png";
            string chassisPath = $"res://Art/Monsters/Bodies/chassis_{save.CurrentChassis.ToString().ToLowerInvariant()}.png";
            _profileImage.Texture = ResourceLoader.Exists(bodyPath)
                ? GD.Load<Texture2D>(bodyPath)
                : ResourceLoader.Exists(chassisPath)
                    ? GD.Load<Texture2D>(chassisPath)
                    : GD.Load<Texture2D>("res://Assets/UI/monster_profile_placeholder.svg");
            _profileImage.Modulate = _lair.BodyTint ?? Colors.White;
        }

        private void RefreshEvolutionChoices()
        {
            foreach (Node child in _dashboardContent.GetChildren().Where(node => node.Name.ToString().StartsWith("Evolution_")))
                child.QueueFree();

            foreach (EvolutionFormDef form in _evolution.GetFormsForActiveFamily())
            {
                bool canEvolve = _evolution.CheckFormEligibility(form.FormId, out List<string> reasons);
                var button = new Button
                {
                    Name = $"Evolution_{Regex.Replace(form.FormId, "[^A-Za-z0-9_]", "_")}",
                    Text = $"Evolve: {form.DisplayName} (Stage {form.RequiredStage})",
                    Disabled = !canEvolve,
                    TooltipText = canEvolve ? form.PathId : string.Join("\n", reasons)
                };
                string formId = form.FormId;
                button.Pressed += () => _evolution.TryEvolveToForm(formId);
                button.CustomMinimumSize = new Vector2(0, 64);
                _dashboardContent.AddChild(button);
            }
        }
    }
}
