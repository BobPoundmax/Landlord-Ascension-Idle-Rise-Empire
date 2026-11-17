using System;
using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Systems
{
    /// <summary>
    /// Tax withheld at collection (02 §4, D-025): TaxRate_group = max(floor, start - cuts).
    /// v0 (S1-8): group staff cuts only. Foundation tree, ad streak / tax bundle and the Tax Consultant
    /// wallet card join in S2-2 and S3-8. Tax never pushes Cash below zero: it is a share of collected money.
    /// </summary>
    public static class TaxSystem
    {
        public static double StaffCut(BalanceData balance, RunState run, int group)
        {
            var hired = Math.Min(run.Groups[group].StaffHired, balance.TaxStaff.Count);
            var cut = 0.0;
            for (var s = 0; s < hired; s++) cut += balance.TaxStaff[s].TaxCut;
            return cut;
        }

        public static double TaxRate(BalanceData balance, GameState state, int group)
        {
            var e = balance.Economy;
            return Math.Max(e.TaxFloor, e.TaxStart - StaffCut(balance, state.Run, group));
        }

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
