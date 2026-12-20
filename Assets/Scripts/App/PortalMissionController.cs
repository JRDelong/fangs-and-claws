// Assets/Scripts/App/PortalMissionController.cs
using System;
using System.Collections.Generic;
using Godot;
using PortalMonster.Core;

namespace PortalMonster.App
{
    public partial class PortalMissionController : Node
    {
        [Signal]
        public delegate void MissionCompletedEventHandler(string missionId, int epEarned, string summaryLog);

        [Signal]
        public delegate void ActionFailedEventHandler(string reason);

        [Export] public NodePath LairControllerPath { get; set; } = string.Empty;

        private readonly Dictionary<string, MonsterFamilyDef> _families =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, PortalMissionDef> _missions =
            new(StringComparer.OrdinalIgnoreCase);

        private LairController? _lair;

        public override void _Ready()
        {
            if (!string.IsNullOrEmpty(LairControllerPath))
                _lair = GetNodeOrNull<LairController>(LairControllerPath);

            foreach (MonsterFamilyDef fam in GameDataLoader.LoadFamilies($"{GameDataLoader.DataRoot}/Families"))
                _families[fam.FamilyId] = fam;

            foreach (PortalMissionDef mission in PortalMissionRunner.CreateChapter1StarterMissions())
                _missions[mission.MissionId] = mission;
        }

        public void BindLair(LairController lair)
        {
            _lair = lair;
        }

        public IReadOnlyCollection<PortalMissionDef> GetChapter1Missions() => _missions.Values;

        public PortalMissionReport? DispatchMission(string missionId, string? skillOverride = null)
        {
            if (_lair?.ActiveSave == null)
            {
                EmitSignal(SignalName.ActionFailed, "No active monster loaded.");
                return null;
            }

            GameSaveData save = _lair.ActiveSave;
            if (!_families.TryGetValue(save.Monster.FamilyId, out MonsterFamilyDef? family))
            {
                EmitSignal(SignalName.ActionFailed, $"Unknown family '{save.Monster.FamilyId}'.");
                return null;
            }

            if (!_missions.TryGetValue(missionId, out PortalMissionDef? mission))
            {
                EmitSignal(SignalName.ActionFailed, $"Unknown mission '{missionId}'.");
                return null;
            }

            PortalMissionReport report = PortalMissionRunner.RunMission(
                save.Monster,
                family,
                save.CurrentSize,
                mission,
                () => (int)GD.Randi() % 10 + 1,
                skillOverride);

            save.Evolution.EvolutionPoints += report.EpEarned;
            foreach (var reward in report.ResourcesEarned)
                _lair.AddResource(reward.Key, reward.Value, autoSave: false);

            _lair.SaveNow();

            string summary = string.Join("\n", report.LogLines);
            EmitSignal(SignalName.MissionCompleted, mission.MissionId, report.EpEarned, summary);
            return report;
        }
    }
}

