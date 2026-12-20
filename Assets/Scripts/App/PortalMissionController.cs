// Assets/Scripts/App/PortalMissionController.cs
using System;
using System.Collections.Generic;
using System.Linq;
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
        private ThreatRulesetDef _threatRules = new();
        private readonly List<NationDef> _nations = new();
        private readonly List<SRankHunterDef> _sRankHunters = new();

        private LairController? _lair;

        public override void _Ready()
        {
            if (!string.IsNullOrEmpty(LairControllerPath))
                _lair = GetNodeOrNull<LairController>(LairControllerPath);

            foreach (MonsterFamilyDef fam in GameDataLoader.LoadFamilies($"{GameDataLoader.DataRoot}/Families"))
                _families[fam.FamilyId] = fam;

            foreach (PortalMissionDef mission in PortalMissionRunner.CreateChapter1StarterMissions())
                _missions[mission.MissionId] = mission;

            _threatRules = GameDataLoader.LoadThreatRuleset();
            _nations.AddRange(GameDataLoader.LoadNations());
            _sRankHunters.AddRange(GameDataLoader.LoadSRankHunters());
        }

        public void BindLair(LairController lair)
        {
            _lair = lair;
        }

        public IReadOnlyCollection<PortalMissionDef> GetChapter1Missions() => _missions.Values;
        public IReadOnlyList<NationDef> GetNations() => _nations;

        public PortalMissionReport? DispatchMission(string missionId, string? skillOverride = null, string nationId = "usa")
        {
            if (_lair?.ActiveSave == null)
            {
                EmitSignal(SignalName.ActionFailed, "No active monster loaded.");
                return null;
            }

            GameSaveData save = _lair.ActiveSave;
            ThreatTierResolution threat = ThreatLevelResolver.UpdateState(save.WorldThreat, _threatRules);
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

            NationDef? nation = _nations.FirstOrDefault(item =>
                string.Equals(item.NationId, nationId, StringComparison.OrdinalIgnoreCase));
            if (nation == null)
            {
                EmitSignal(SignalName.ActionFailed, $"Unknown portal destination '{nationId}'.");
                return null;
            }

            PortalMissionReport report = PortalMissionRunner.RunMission(
                save.Monster,
                family,
                save.CurrentSize,
                mission,
                () => (int)GD.Randi() % 10 + 1,
                skillOverride,
                threatCoverPenalty: threat.Tier.CoverPenalty);

            save.Evolution.EvolutionPoints += report.EpEarned;
            save.WorldTurn++;
            report.NationId = nation.NationId;
            report.ThreatTierLabel = threat.Tier.Label;
            report.ResponsePool = new List<string>(threat.Tier.PrimaryResponsePool);
            if (threat.Tier.Tier >= 7)
            {
                SRankAvailabilityResolution sRank = SRankAvailabilityResolver.ResolveForNation(
                    nation.NationId,
                    save.WorldTurn,
                    _nations,
                    _sRankHunters,
                    save.TrustByNation,
                    save.SRankAvailability);
                report.SRankAvailability = sRank;
                if (sRank.IsDomestic && !string.IsNullOrEmpty(sRank.HunterId))
                {
                    report.ResponsePool.Remove("hunter_s_rank");
                    report.ResponsePool.Insert(0, sRank.HunterName);
                }
                else
                {
                    report.ResponsePool = sRank.ResponsePool;
                }
                report.LogLines.Add(sRank.Summary);
            }

            foreach (var reward in report.ResourcesEarned)
                _lair.AddResource(reward.Key, reward.Value, autoSave: false);

            _lair.SaveNow();

            string summary = $"{nation.DisplayName} · Threat: {report.ThreatTierLabel}\nDefenders: {string.Join(", ", report.ResponsePool)}\n" +
                string.Join("\n", report.LogLines);
            EmitSignal(SignalName.MissionCompleted, mission.MissionId, report.EpEarned, summary);
            return report;
        }
    }
}

