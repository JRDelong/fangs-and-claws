// Assets/Scripts/Core/PortalMissionRunner.cs
using System;
using System.Collections.Generic;

namespace PortalMonster.Core
{
    public class PortalMissionDef
    {
        public string MissionId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public bool InPopulatedHumanZone { get; set; } = true;
        public string DefaultSkill { get; set; } = "Prowl";
        public List<ObserverKind> Observers { get; set; } = new();
        public int EpReward { get; set; } = 3;
        public int BonusCoreEp { get; set; } = 1;
        public Dictionary<string, int> ResourceRewards { get; set; } =
            new(StringComparer.OrdinalIgnoreCase);
    }

    public class PortalMissionReport
    {
        public string MissionId { get; set; } = string.Empty;
        public string NationId { get; set; } = string.Empty;
        public string ThreatTierLabel { get; set; } = string.Empty;
        public List<string> ResponsePool { get; set; } = new();
        public SRankAvailabilityResolution? SRankAvailability { get; set; }
        public bool ExtractedCleanly { get; set; }
        public bool CoverBrokenAtAnyPoint { get; set; }
        public int EpEarned { get; set; }
        public Dictionary<string, int> ResourcesEarned { get; set; } =
            new(StringComparer.OrdinalIgnoreCase);
        public List<InfiltrationCheckResult> Checks { get; set; } = new();
        public List<string> LogLines { get; set; } = new();
    }

    public static class PortalMissionRunner
    {
        public static List<PortalMissionDef> CreateChapter1StarterMissions() => new()
        {
            new PortalMissionDef
            {
                MissionId = "alley_scavenge",
                DisplayName = "Back-Alley Dumpster Run",
                InPopulatedHumanZone = true,
                DefaultSkill = "Prowl",
                Observers = new List<ObserverKind>
                {
                    ObserverKind.Civilian,
                    ObserverKind.CctvCamera
                },
                EpReward = 3,
                BonusCoreEp = 1,
                ResourceRewards = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Biomass"] = 3,
                    ["Scrap"] = 2
                }
            },
            new PortalMissionDef
            {
                MissionId = "precinct_perimeter",
                DisplayName = "Police Precinct Perimeter",
                InPopulatedHumanZone = true,
                DefaultSkill = "Scouting",
                Observers = new List<ObserverKind>
                {
                    ObserverKind.PatrolOfficer,
                    ObserverKind.CctvCamera,
                    ObserverKind.ThermalOrBiometricSensor
                },
                EpReward = 5,
                BonusCoreEp = 2,
                ResourceRewards = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Scrap"] = 4,
                    ["Monster Parts"] = 2,
                    ["Portal Fragments"] = 1
                }
            }
        };

        public static PortalMissionReport RunMission(
            CreatedMonster monster,
            MonsterFamilyDef family,
            SizeCategory currentSize,
            PortalMissionDef mission,
            Func<int> rollDie,
            string? skillOverride = null,
            CoverSceneState? sceneState = null,
            int threatCoverPenalty = 0)
        {
            var report = new PortalMissionReport
            {
                MissionId = mission.MissionId
            };

            string skill = string.IsNullOrWhiteSpace(skillOverride)
                ? mission.DefaultSkill
                : skillOverride;

            if (!mission.InPopulatedHumanZone)
                sceneState?.BreakCover(CoverBreakTrigger.LeavingPopulatedHumanZone);

            bool coverBroken = sceneState?.IsBroken ?? false;
            int alertsTriggered = 0;

            foreach (ObserverKind kind in mission.Observers)
            {
                ObserverProfile observer = InfiltrationResolver.CreateDefaultObserver(kind);
                CoverEvaluation preview = InfiltrationResolver.EvaluateObserverCover(
                    monster,
                    family,
                    currentSize,
                    observer,
                    mission.InPopulatedHumanZone,
                    coverBroken,
                    threatCoverPenalty);

                bool skillEligible = family.MundaneCover.CoveredSkills
                    .Exists(s => string.Equals(s, skill, StringComparison.OrdinalIgnoreCase));

                int roll = skillEligible && preview.GrantsEdge
                    ? Math.Max(rollDie(), rollDie())
                    : rollDie();

                InfiltrationCheckResult check = InfiltrationResolver.ResolveObserverCheck(
                    monster,
                    family,
                    currentSize,
                    skill,
                    roll,
                    observer,
                    mission.InPopulatedHumanZone,
                    coverBroken,
                    threatCoverPenalty);

                report.Checks.Add(check);

                if (check.CoverBroken)
                {
                    coverBroken = true;
                    sceneState?.BreakCover(CoverBreakTrigger.AlertTriggered);
                    alertsTriggered++;
                }

                report.LogLines.Add(
                    $"{kind}: rolled {roll} -> total {check.TotalScore} vs TN {observer.TargetNumber} ({check.ResultingAwareness})");
            }

            report.CoverBrokenAtAnyPoint = coverBroken;
            report.ExtractedCleanly = alertsTriggered <= 1;

            bool hasCorePredator = monster.TraitIds.Exists(
                id => string.Equals(id, "core_predator", StringComparison.OrdinalIgnoreCase));

            if (report.ExtractedCleanly)
            {
                int coreBonus = mission.BonusCoreEp + (hasCorePredator ? 1 : 0);
                report.EpEarned = mission.EpReward + coreBonus;

                foreach (var kvp in mission.ResourceRewards)
                    report.ResourcesEarned[kvp.Key] = kvp.Value;

                report.LogLines.Add($"Extracted with {report.EpEarned} EP.");
            }
            else
            {
                report.EpEarned = Math.Max(1, mission.EpReward / 2);
                foreach (var kvp in mission.ResourceRewards)
                    report.ResourcesEarned[kvp.Key] = Math.Max(1, kvp.Value / 2);

                report.LogLines.Add($"Forced retreat under alert; salvaged {report.EpEarned} EP.");
            }

            return report;
        }
    }
}

