using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public partial class LairScreen : Control
    {
        [Export] public NodePath LairControllerPath { get; set; } = "../../LairController";
        [Export] public NodePath EvolutionTreeControllerPath { get; set; } = "../../EvolutionTreeController";

        private LairController _lair = null!;
        private EvolutionTreeController _evolution = null!;
        private Label _monsterHeader = null!;
        private Label _coreLabel = null!;
        private Label _lairDescriptionLabel = null!;
        private Label _territoryLabel = null!;
        private Label _threatLabel = null!;
        private Label _evolutionProgressLabel = null!;
        private ProgressBar _threatProgress = null!;
        private Label _ratingsLabel = null!;
        private ProgressBar _foodBar = null!;
        private ProgressBar _resourcesBar = null!;
        private ProgressBar _dangerBar = null!;
        private ProgressBar _stabilityBar = null!;
        private Label _stockpileLabel = null!;
        private Label _modulesLabel = null!;
        private VBoxContainer _moduleSlotsContainer = null!;
        private Label _statusLabel = null!;
        private Button _buildDenButton = null!;
        private Button _buildWardButton = null!;
        private Button _expandSlotsButton = null!;

        private static readonly Dictionary<string, int> DenCosts = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Biomass"] = 2,
            ["Scrap"] = 1
        };

        private static readonly Dictionary<string, int> WardCosts = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Scrap"] = 2,
            ["Portal Fragments"] = 1
        };

        private static readonly Dictionary<string, int> ExpansionCosts = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Biomass"] = 3,
            ["Scrap"] = 3
        };

        public override void _Ready()
        {
            _lair = GetNode<LairController>(LairControllerPath);
            _evolution = GetNode<EvolutionTreeController>(EvolutionTreeControllerPath);
            Node content = GetNode("Margin/Scroll/PageCard/Content");

            _monsterHeader = FindPart<Label>(content, "MonsterHeader");
            _coreLabel = FindPart<Label>(content, "CoreLabel");
            _lairDescriptionLabel = FindPart<Label>(content, "LairDescriptionLabel");
            _territoryLabel = FindPart<Label>(content, "TerritoryLabel");
            _threatLabel = FindPart<Label>(content, "ThreatLabel");
            _evolutionProgressLabel = FindPart<Label>(content, "EvolutionProgressLabel");
            _threatProgress = FindPart<ProgressBar>(content, "ThreatProgressBar");
            _ratingsLabel = FindPart<Label>(content, "RatingsLabel");
            _foodBar = FindPart<ProgressBar>(content, "FoodBar");
            _resourcesBar = FindPart<ProgressBar>(content, "ResourcesBar");
            _dangerBar = FindPart<ProgressBar>(content, "DangerBar");
            _stabilityBar = FindPart<ProgressBar>(content, "StabilityBar");
            _stockpileLabel = FindPart<Label>(content, "StockpileLabel");
            _modulesLabel = FindPart<Label>(content, "ModulesLabel");
            _moduleSlotsContainer = FindPart<VBoxContainer>(content, "ModuleSlotsContainer");
            _statusLabel = FindPart<Label>(content, "StatusLabel");
            _buildDenButton = FindPart<Button>(content, "BuildDenButton");
            _buildWardButton = FindPart<Button>(content, "BuildWardButton");
            _expandSlotsButton = FindPart<Button>(content, "ExpandSlotsButton");

            _buildDenButton.Pressed += BuildDen;
            _buildWardButton.Pressed += BuildWard;
            _expandSlotsButton.Pressed += ExpandSlots;
            FindPart<Button>(content, "ChangeTerritoryButton").Pressed += () =>
            {
                _lair.SetCurrentLocation(GameLocation.Territory);
            };
            _lair.LairChanged += Refresh;
            _lair.ActionFailed += message => _statusLabel.Text = message;
            Refresh();
        }

        private static T FindPart<T>(Node root, string name) where T : Node
        {
            Node? node = root.FindChild(name, recursive: true, owned: false);
            return node as T ?? throw new InvalidOperationException($"Lair screen is missing {typeof(T).Name} '{name}'.");
        }

        public void Open()
        {
            Refresh();
            Visible = true;
        }

        private void Refresh()
        {
            GameSaveData? save = _lair.ActiveSave;
            if (save == null)
            {
                _monsterHeader.Text = "No active monster";
                _coreLabel.Text = "No core selected";
                _lairDescriptionLabel.Text = "No lair established";
                _territoryLabel.Text = "Choose a monster and claim its first territory.";
                _threatLabel.Text = string.Empty;
                _evolutionProgressLabel.Text = string.Empty;
                _threatProgress.Value = 0;
                _ratingsLabel.Text = "TERRITORY RATINGS";
                _foodBar.Value = _resourcesBar.Value = _dangerBar.Value = _stabilityBar.Value = 0;
                _stockpileLabel.Text = "Stockpile\nNo resources stored";
                _modulesLabel.Text = string.Empty;
                ClearModuleSlots();
                SetBuildAvailability(false);
                _statusLabel.Text = "Create or load a monster to manage its lair.";
                return;
            }

            TerritoryRatings ratings = save.Lair.Ratings;
            TerritoryBiomeDef? territory = TerritoryBiomeCatalog.All.FirstOrDefault(
                item => string.Equals(item.Id, save.Lair.TerritoryId, StringComparison.OrdinalIgnoreCase));
            TerritoryGridState map = _lair.GetTerritoryMapState();
            _monsterHeader.Text = $"{save.Monster.Name}  |  {save.Monster.FamilyId}";
            _coreLabel.Text = $"F-Rank Core  |  {save.Monster.CoreAppearance}";
            _lairDescriptionLabel.Text = string.IsNullOrWhiteSpace(save.Monster.LairDescription)
                ? "Lair description not set."
                : save.Monster.LairDescription;
            _territoryLabel.Text = territory == null
                ? $"Starting ground not claimed  |  Map position {map.PlayerX + 1}, {map.PlayerY + 1}"
                : $"{territory.DisplayName}  |  Map position {map.PlayerX + 1}, {map.PlayerY + 1}";

            ThreatTierResolution threat = _lair.GetThreatStatus();
            _threatLabel.Text = $"WORLD THREAT  |  Tier {threat.Tier.Tier}: {threat.Tier.Label}\n" +
                $"Stage {threat.Tier.WorldStage}  |  {(threat.Tier.ManaAwakened ? "Mana Awakened" : "Pre-Awakening")}  |  " +
                $"Score {save.WorldThreat.ThreatScore}  |  Cover Penalty -{threat.Tier.CoverPenalty}";
            _threatProgress.Value = threat.Progress01 * 100.0;

            EvolutionFormDef? nextForm = _evolution.GetFormsForActiveFamily()
                .Where(form => form.RequiredStage > save.Monster.EvolutionStage)
                .OrderBy(form => form.RequiredStage)
                .FirstOrDefault();
            _evolutionProgressLabel.Text = nextForm == null
                ? $"EVOLUTION  |  {save.Evolution.EvolutionPoints} EP  |  No higher stages are listed."
                : $"EVOLUTION  |  {save.Evolution.EvolutionPoints} EP\n" +
                  $"Stage {nextForm.RequiredStage} needs {nextForm.RequiredStage} traits purchased after creation: " +
                  $"{Math.Max(0, save.Evolution.TraitsPurchasedSinceCreation)}/{nextForm.RequiredStage}.";

            _ratingsLabel.Text = "TERRITORY RATINGS  |  SCALE 1-10";
            _foodBar.Value = ratings.Food * 10;
            _resourcesBar.Value = ratings.Resources * 10;
            _dangerBar.Value = ratings.Danger * 10;
            _stabilityBar.Value = ratings.Stability * 10;

            _stockpileLabel.Text = "STORED RESOURCES\n" + (save.Lair.Stockpile.Count == 0
                ? "No resources stored"
                : string.Join("\n", save.Lair.Stockpile.OrderBy(item => item.Key)
                    .Select(item => $"{item.Key}     {item.Value}")));

            InstalledModule? seed = save.Lair.Modules.FirstOrDefault(module => module.IsSeedModule);
            _modulesLabel.Text = $"SPECIES SEED  |  {seed?.Name ?? save.Monster.SeedModuleName}\n" +
                $"{save.Lair.UnusedModuleSlots} open module slots of {save.Lair.TotalModuleSlots}";
            RefreshModuleSlots(save);

            Dictionary<string, int> denCost = _lair.GetAdjustedBuildCost(DenCosts);
            Dictionary<string, int> wardCost = _lair.GetAdjustedBuildCost(WardCosts);
            _buildDenButton.Text = $"Build Sheltered Den\n{FormatCost(denCost)}";
            _buildWardButton.Text = $"Build Portal Ward Relay\n{FormatCost(wardCost)}";
            _expandSlotsButton.Text = $"Expand Lair (+1 slot)\n{FormatCost(ExpansionCosts)}";
            SetBuildAvailability(true);
            _buildDenButton.Disabled = !CanAfford(denCost, requiresSlot: true);
            _buildWardButton.Disabled = !CanAfford(wardCost, requiresSlot: true);
            _expandSlotsButton.Disabled = !CanAfford(ExpansionCosts, requiresSlot: false);
            _statusLabel.Text = "Builder reduces a module's total resource cost by 1. Lair expansion has no discount.";
        }

        private void SetBuildAvailability(bool hasSave)
        {
            _buildDenButton.Disabled = !hasSave;
            _buildWardButton.Disabled = !hasSave;
            _expandSlotsButton.Disabled = !hasSave;
        }

        private static string FormatCost(Dictionary<string, int> costs) =>
            string.Join("   ", costs.Select(cost => $"{cost.Key} {cost.Value}"));

        private bool CanAfford(Dictionary<string, int> costs, bool requiresSlot)
        {
            if (requiresSlot && _lair.ActiveSave?.Lair.UnusedModuleSlots <= 0)
                return false;
            return costs.All(cost => _lair.GetResourceCount(cost.Key) >= cost.Value);
        }

        private void ClearModuleSlots()
        {
            foreach (Node child in _moduleSlotsContainer.GetChildren())
                child.QueueFree();
        }

        private void RefreshModuleSlots(GameSaveData save)
        {
            ClearModuleSlots();
            List<InstalledModule> installed = save.Lair.Modules.Where(module => !module.IsSeedModule).ToList();
            for (int slot = 0; slot < save.Lair.TotalModuleSlots; slot++)
            {
                InstalledModule? module = slot < installed.Count ? installed[slot] : null;
                string bonuses = module == null || module.Bonuses.Count == 0
                    ? string.Empty
                    : "\n" + string.Join("   ", module.Bonuses.Select(bonus => $"{bonus.Key} +{bonus.Value}"));
                var slotCard = new PanelContainer { ThemeTypeVariation = "SectionCard" };
                var slotLabel = new Label
                {
                    Text = module == null
                        ? $"SLOT {slot + 1}  |  Empty\nAvailable for a lair module."
                        : $"SLOT {slot + 1}  |  {module.Name}{bonuses}",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    CustomMinimumSize = new Vector2(0, 50)
                };
                slotCard.AddChild(slotLabel);
                _moduleSlotsContainer.AddChild(slotCard);
            }
        }

        private void BuildDen()
        {
            if (_lair.TryBuildModule("Sheltered Den", DenCosts,
                    new Dictionary<string, int> { ["Shelter"] = 1 },
                    "A sheltered chamber that improves lair protection."))
                _statusLabel.Text = "Sheltered Den built. Shelter +1.";
        }

        private void BuildWard()
        {
            if (_lair.TryBuildModule("Portal Ward Relay", WardCosts,
                    new Dictionary<string, int> { ["Ward"] = 1 },
                    "A relay that strengthens the lair against portal effects."))
                _statusLabel.Text = "Portal Ward Relay built. Ward +1.";
        }

        private void ExpandSlots()
        {
            if (_lair.TryExpandModuleSlots(1, ExpansionCosts))
                _statusLabel.Text = "Lair expanded. Added one module slot.";
        }
    }
}
