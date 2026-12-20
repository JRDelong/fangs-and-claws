using System;
using System.Collections.Generic;
using System.Linq;

namespace PortalMonster.Core
{
    public sealed class SRankHunterDef
    {
        public string HunterId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string NationId { get; set; } = string.Empty;
        public int TransitTurnsDomestic { get; set; }
        public int TransitTurnsLoanMin { get; set; } = 1;
        public int TransitTurnsLoanMax { get; set; } = 3;
        public int RecoveryTurnsOnDefeat { get; set; } = 6;
    }

    public sealed class NationLoanDef
    {
        public string PartnerNationId { get; set; } = string.Empty;
        public int MinTrustForLoan { get; set; }
        public int TransitTurnsLoan { get; set; } = 1;
    }

    public sealed class NationDef
    {
        public string NationId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string DomesticHunterId { get; set; } = string.Empty;
        public int? MinTrustForLoan { get; set; }
        public List<NationLoanDef> LoanPartners { get; set; } = new();
    }

    public sealed class SRankAvailabilityState
    {
        public Dictionary<string, int> RecoveryUntilTurn { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, SRankLoanArrival> LoanArrivals { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class SRankLoanArrival
    {
        public string HunterId { get; set; } = string.Empty;
        public string SourceNationId { get; set; } = string.Empty;
        public int ArrivalTurn { get; set; }
    }

    public sealed class SRankAvailabilityResolution
    {
        public string RequestedNationId { get; set; } = string.Empty;
        public string HunterId { get; set; } = string.Empty;
        public string HunterName { get; set; } = string.Empty;
        public string SourceNationId { get; set; } = string.Empty;
        public bool IsDomestic { get; set; }
        public bool IsLoan { get; set; }
        public bool IsInTransit { get; set; }
        public int ArrivalTurn { get; set; }
        public List<string> ResponsePool { get; set; } = new();
        public string Summary { get; set; } = string.Empty;
    }

    public static class SRankAvailabilityResolver
    {
        public static SRankAvailabilityResolution ResolveForNation(
            string nationId,
            int currentTurn,
            IReadOnlyCollection<NationDef> nations,
            IReadOnlyCollection<SRankHunterDef> hunters,
            IReadOnlyDictionary<string, int> trustByNation,
            SRankAvailabilityState availability)
        {
            NationDef? nation = nations.FirstOrDefault(item => IdEquals(item.NationId, nationId));
            if (nation == null)
                throw new ArgumentException($"Unknown nation '{nationId}'.", nameof(nationId));

            SRankHunterDef? domestic = hunters.FirstOrDefault(item => IdEquals(item.HunterId, nation.DomesticHunterId));
            if (domestic != null && IsReady(domestic, currentTurn, availability))
                return ReadyResult(nation, domestic, isDomestic: true, currentTurn);

            if (availability.LoanArrivals.TryGetValue(nation.NationId, out SRankLoanArrival? pending))
            {
                SRankHunterDef? assignedHunter = hunters.FirstOrDefault(item => IdEquals(item.HunterId, pending.HunterId));
                NationDef? sourceNation = nations.FirstOrDefault(item => IdEquals(item.NationId, pending.SourceNationId));
                if (assignedHunter != null && sourceNation != null)
                {
                    bool inTransit = currentTurn < pending.ArrivalTurn;
                    return new SRankAvailabilityResolution
                    {
                        RequestedNationId = nation.NationId,
                        HunterId = assignedHunter.HunterId,
                        HunterName = assignedHunter.Name,
                        SourceNationId = sourceNation.NationId,
                        IsLoan = true,
                        IsInTransit = inTransit,
                        ArrivalTurn = pending.ArrivalTurn,
                        ResponsePool = inTransit ? FallbackPool() : new List<string> { assignedHunter.HunterId },
                        Summary = inTransit
                            ? $"{assignedHunter.Name} is in transit from {sourceNation.DisplayName}; local defenders hold until turn {pending.ArrivalTurn}."
                            : $"{assignedHunter.Name} has arrived from {sourceNation.DisplayName} and is available."
                    };
                }
            }

            foreach (NationLoanDef loan in nation.LoanPartners)
            {
                int trust = trustByNation.TryGetValue(loan.PartnerNationId, out int value) ? value : 0;
                if (trust < loan.MinTrustForLoan)
                    continue;

                NationDef? partner = nations.FirstOrDefault(item => IdEquals(item.NationId, loan.PartnerNationId));
                SRankHunterDef? hunter = partner == null
                    ? null
                    : hunters.FirstOrDefault(item => IdEquals(item.HunterId, partner.DomesticHunterId));
                if (hunter == null || !IsReady(hunter, currentTurn, availability))
                    continue;

                int transit = Math.Clamp(loan.TransitTurnsLoan, hunter.TransitTurnsLoanMin, hunter.TransitTurnsLoanMax);
                int arrivalTurn = currentTurn + transit;
                availability.LoanArrivals[nation.NationId] = new SRankLoanArrival
                {
                    HunterId = hunter.HunterId,
                    SourceNationId = partner!.NationId,
                    ArrivalTurn = arrivalTurn
                };
                return new SRankAvailabilityResolution
                {
                    RequestedNationId = nation.NationId,
                    HunterId = hunter.HunterId,
                    HunterName = hunter.Name,
                    SourceNationId = partner!.NationId,
                    IsLoan = true,
                    IsInTransit = transit > 0,
                    ArrivalTurn = arrivalTurn,
                    ResponsePool = FallbackPool(),
                    Summary = $"{hunter.Name} is requested from {partner.DisplayName}; local defenders hold until turn {arrivalTurn}."
                };
            }

            string reason = domestic == null
                ? $"{nation.DisplayName} has no domestic S-rank and no ready allied loan."
                : $"{domestic.Name} is recovering and no ready allied loan is available.";
            return new SRankAvailabilityResolution
            {
                RequestedNationId = nation.NationId,
                ArrivalTurn = currentTurn,
                ResponsePool = FallbackPool(),
                Summary = $"{reason} Fallback defenders dispatched."
            };
        }

        public static void RecordDefeat(SRankAvailabilityState state, SRankHunterDef hunter, int currentTurn)
        {
            state.RecoveryUntilTurn[hunter.HunterId] = currentTurn + hunter.RecoveryTurnsOnDefeat;
        }

        private static bool IsReady(SRankHunterDef hunter, int currentTurn, SRankAvailabilityState state) =>
            !state.RecoveryUntilTurn.TryGetValue(hunter.HunterId, out int recoveryTurn) || currentTurn >= recoveryTurn;

        private static SRankAvailabilityResolution ReadyResult(NationDef nation, SRankHunterDef hunter, bool isDomestic, int currentTurn) => new()
        {
            RequestedNationId = nation.NationId,
            HunterId = hunter.HunterId,
            HunterName = hunter.Name,
            SourceNationId = nation.NationId,
            IsDomestic = isDomestic,
            ArrivalTurn = currentTurn + hunter.TransitTurnsDomestic,
            ResponsePool = new List<string> { hunter.HunterId },
            Summary = $"{hunter.Name} is available for domestic deployment."
        };

        private static List<string> FallbackPool() => new()
        {
            "hunter_a_rank",
            "hunter_a_rank",
            "mana_reactor_battery"
        };

        private static bool IdEquals(string left, string right) =>
            string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }
}
