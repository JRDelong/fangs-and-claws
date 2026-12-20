using System;
using System.Linq;
using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public partial class HumanWorldScreen : Control
    {
        [Export] public NodePath LairControllerPath { get; set; } = "../../LairController";
        [Export] public NodePath PortalMissionControllerPath { get; set; } = "../../PortalMissionController";

        private LairController _lair = null!;
        private PortalMissionController _portal = null!;
        private OptionButton _nationOption = null!;
        private Label _locationLabel = null!;
        private Label _threatLabel = null!;
        private Label _missionLog = null!;

        public override void _Ready()
        {
            _lair = GetNode<LairController>(LairControllerPath);
            _portal = GetNode<PortalMissionController>(PortalMissionControllerPath);
            Node content = GetNode("Margin/Scroll/PageCard/Content");
            _nationOption = FindPart<OptionButton>(content, "NationOption");
            _locationLabel = FindPart<Label>(content, "LocationLabel");
            _threatLabel = FindPart<Label>(content, "ThreatLabel");
            _missionLog = FindPart<Label>(content, "MissionLog");

            foreach (NationDef nation in _portal.GetNations().OrderBy(item => item.DisplayName))
            {
                _nationOption.AddItem(nation.DisplayName);
                _nationOption.SetItemMetadata(_nationOption.ItemCount - 1, nation.NationId);
            }

            GetNode<Button>("Margin/Scroll/PageCard/Content/MissionCards/AlleyCard/RunButton").Pressed +=
                () => RunMission("alley_scavenge");
            GetNode<Button>("Margin/Scroll/PageCard/Content/MissionCards/PrecinctCard/RunButton").Pressed +=
                () => RunMission("precinct_perimeter");
            GetNode<Button>("Margin/Scroll/PageCard/Content/ReturnToTerritoryButton").Pressed +=
                () => _lair.SetCurrentLocation(GameLocation.Territory);

            _portal.MissionCompleted += (missionId, ep, summary) => _missionLog.Text = $"{missionId}  ·  +{ep} EP\n{summary}";
            _portal.ActionFailed += message => _missionLog.Text = message;
            _lair.LairChanged += Refresh;
            Refresh();
        }

        private static T FindPart<T>(Node root, string name) where T : Node
        {
            Node? node = root.FindChild(name, recursive: true, owned: false);
            return node as T ?? throw new InvalidOperationException($"Human world screen is missing {typeof(T).Name} '{name}'.");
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
                _locationLabel.Text = "No monster is beyond the portal.";
                _threatLabel.Text = string.Empty;
                return;
            }

            TerritoryGridState map = _lair.GetTerritoryMapState();
            TerritoryBiomeDef biome = TerritoryGridGenerator.GetBiomeAt(map, map.PlayerX, map.PlayerY);
            _locationLabel.Text = $"{save.Monster.Name} is in the human world, reached from {biome.DisplayName} at territory {map.PlayerX + 1}, {map.PlayerY + 1}.";
            ThreatTierResolution threat = _lair.GetThreatStatus();
            _threatLabel.Text = $"WORLD RESPONSE  ·  TIER {threat.Tier.Tier}: {threat.Tier.Label}\n" +
                $"Threat score {save.WorldThreat.ThreatScore}  ·  {string.Join(", ", threat.Tier.PrimaryResponsePool)}";
        }

        private void RunMission(string missionId)
        {
            if (_nationOption.Selected < 0)
                return;
            string nationId = _nationOption.GetItemMetadata(_nationOption.Selected).AsString();
            _portal.DispatchMission(missionId, nationId: nationId);
        }
    }
}
