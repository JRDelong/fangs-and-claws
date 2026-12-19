// Assets/Scripts/App/GameHudBinder.cs
using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public partial class GameHudBinder : Control
    {
        [Export] public NodePath CreationPath { get; set; } = "../CreationController";
        [Export] public NodePath LairPath { get; set; } = "../LairController";
        [Export] public NodePath PortalPath { get; set; } = "../PortalMissionController";
        [Export] public NodePath EvolutionPath { get; set; } = "../EvolutionTreeController";
        [Export] public NodePath StatusLabelPath { get; set; } = "StatusLabel";

        private CreationController _creation = null!;
        private LairController _lair = null!;
        private PortalMissionController _portal = null!;
        private EvolutionTreeController _evolution = null!;
        private Label _status = null!;

        public override void _Ready()
        {
            _creation = GetNode<CreationController>(CreationPath);
            _lair = GetNode<LairController>(LairPath);
            _portal = GetNode<PortalMissionController>(PortalPath);
            _evolution = GetNode<EvolutionTreeController>(EvolutionPath);
            _status = GetNode<Label>(StatusLabelPath);

            _creation.MonsterCreated += (name, familyId) =>
                _status.Text = $"Created {name} ({familyId})";
            _creation.ValidationFailed += errors =>
                _status.Text = errors;
            _portal.MissionCompleted += (missionId, ep, log) =>
                _status.Text = $"{missionId}: +{ep} EP\n{log}";
            _evolution.EvolutionChanged += () =>
                _status.Text = "Evolution updated.";
        }

        public void OnQuickCreateRatPupPressed()
        {
            _creation.ResetDraft();
            _creation.SetMonsterName("Squeak");
            _creation.SelectSpecies("rat_pup");
            _creation.SetPredatorArray(1, 4, 2, 3, 2, 3);
            _creation.SelectOrigin("wild_spawn");
            _creation.ToggleTrait("ambush_hunter");
            _creation.ToggleTrait("keen_senses");
            _creation.ToggleTrait("swift");
            _creation.SelectFlaw("territorial");
            _creation.ToggleTrainedSkill("Prowl");
            _creation.ToggleTrainedSkill("Sense");
            _creation.ToggleTrainedSkill("Scouting");
            _creation.ToggleTrainedSkill("Traverse");
            _creation.ToggleTrainedSkill("Athletics");
            _creation.SetCoreAndLair("Amber shard", "Pipe nest beneath an alley");
            _creation.TryFinalizeCreation(out _, out _);
        }

        public void OnRunAlleyMissionPressed() =>
            _portal.DispatchMission("alley_scavenge");

        public void OnBuyClawsTraitPressed() =>
            _evolution.TryBuyTrait("claws", epCost: 3);
    }
}
