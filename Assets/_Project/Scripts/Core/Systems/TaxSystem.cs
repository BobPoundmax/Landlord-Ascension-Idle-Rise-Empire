using System;
using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Systems
{
    /// <summary>Tax rate of a group with every cut signed separately (02 §4: "each source is labelled").</summary>
    public readonly struct TaxBreakdown
    {
        public TaxBreakdown(double start, double floor, double treeCut, double adCut, double staffCut)
        {
            Start = start;
            Floor = floor;
            TreeCut = treeCut;
            AdCut = adCut;
            StaffCut = staffCut;
        }

        public double Start { get; }
        public double Floor { get; }
        /// <summary>Foundation tree, "Lawyers" cluster (S3-4).</summary>
        public double TreeCut { get; }
        /// <summary>Ad streak and/or tax bundle (05 §2.1).</summary>
        public double AdCut { get; }
        /// <summary>Hired tax staff of this group (04 §3.1).</summary>
        public double StaffCut { get; }

        public double Rate => Math.Max(Floor, Start - TreeCut - AdCut - StaffCut);
        public bool AtFloor => Start - TreeCut - AdCut - StaffCut <= Floor;
    }

    /// <summary>
    /// Tax withheld at collection (02 §4, D-025): TaxRate_group = max(floor, start - TreeCut - AdCut - StaffCut).
    /// Cuts are percentage points, each source capped (15 pp). Tax never pushes Cash below zero:
    /// it is a share of collected money. Still to join: tree nodes (S3-4), Tax Consultant card and
    /// "Tax holidays" ad (floor for a while, S3-8 / Beta).
    /// </summary>
    public static class TaxSystem
    {
        public static double StaffCut(BalanceData balance, RunState run, int group)
        {
            var hired = Math.Min(run.Groups[group].StaffHired, balance.TaxStaff.Count);
            var cut = 0.0;
            for (var s = 0; s < hired; s++) cut += balance.TaxStaff[s].TaxCut;
            return Math.Min(cut, balance.Economy.SourceTaxCutMax);
        }

        /// <summary>AdBundleCut = BundleCut + min(streak, cap - BundleCut) x 1% (05 §2.1).</summary>
        public static double AdCut(BalanceData balance, MetaState meta)
        {
            var e = balance.Economy;
            var bundle = Math.Min(Math.Max(0, meta.TaxBundleCut), e.SourceTaxCutMax);
            var roomDays = (int)Math.Round((e.SourceTaxCutMax - bundle) / e.AdStreakCutPerDay);
            var streak = Math.Min(Math.Max(0, meta.AdStreakDays), roomDays);
            return Math.Min(e.SourceTaxCutMax, bundle + streak * e.AdStreakCutPerDay);
        }

        /// <summary>Foundation tree cut. The tree arrives in S3-4; until then there are no nodes.</summary>
        public static double TreeCut(BalanceData balance, MetaState meta) => 0;

        public static TaxBreakdown Breakdown(BalanceData balance, GameState state, int group)
        {
            var e = balance.Economy;
            return new TaxBreakdown(e.TaxStart, e.TaxFloor,
                TreeCut(balance, state.Meta), AdCut(balance, state.Meta), StaffCut(balance, state.Run, group));
        }

        public static double TaxRate(BalanceData balance, GameState state, int group) =>
            Breakdown(balance, state, group).Rate;

        public static double TaxRateOfType(BalanceData balance, GameState state, int type) =>
            TaxRate(balance, state, balance.Properties[type].GroupIndex);
    }

    /// <summary>The only way money comes in: Cash, RunEarned and LifetimeEarned move together (02 §1).</summary>
    public static class Treasury
    {
        /// <summary>
        /// Credits net (after-tax) income. With Cash below zero the money pays the debt first,
        /// which is simply Cash going up (02 §5.1).
        /// </summary>
        public static void Receive(GameState state, double net)
        {
            if (!(net > 0)) return;
            state.Run.Cash += net;
            state.Run.RunEarned += net;
            state.Meta.LifetimeEarned += net;
        }
    }
}
