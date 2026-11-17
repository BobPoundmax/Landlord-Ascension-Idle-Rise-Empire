using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Systems
{
    /// <summary>
    /// Maintenance (02 §3.1, D-002): charged from Cash every step, may push it below zero.
    /// Maint_type/s = MaintenanceRate x UnitRent (with tiers) x Count. Prestige and boosts do not raise it.
    /// A type idling on a full storage pays nothing (06 §3 rule 1); a type of an automated group
    /// never idles, so it always pays (D-045).
    /// </summary>
    public static class ExpenseSystem
    {
        /// <summary>Does the type run (earn and pay) right now?</summary>
        public static bool IsWorking(BalanceData balance, RunState run, int type)
        {
            var p = run.Properties[type];
            if (p.Count <= 0) return false;
            if (run.Groups[balance.Properties[type].GroupIndex].AutomationStage > 0) return true;
            return p.Ticks < balance.Economy.MaxTicks;
        }

        /// <summary>Maintenance per second of a type if it works (shown on the card even while idle).</summary>
        public static double MaintenanceOfType(BalanceData balance, RunState run, int type)
        {
            var count = run.Properties[type].Count;
            if (count <= 0) return 0;
            return balance.Economy.MaintenanceRate * IncomeSystem.UnitRent(balance, run, type) * count;
        }

        /// <summary>Maintenance actually charged per second: working types only.</summary>
        public static double MaintenancePerSecond(BalanceData balance, RunState run)
        {
            var total = 0.0;
            for (var i = 0; i < balance.PropertyCount; i++)
                if (IsWorking(balance, run, i)) total += MaintenanceOfType(balance, run, i);
            return total;
        }

        /// <summary>Charges maintenance for <paramref name="dt"/> seconds; returns the amount charged.</summary>
        public static double Advance(BalanceData balance, GameState state, double dt)
        {
            if (!(dt > 0)) return 0;
            var charge = MaintenancePerSecond(balance, state.Run) * dt;
            state.Run.Cash -= charge;
            return charge;
        }
    }
}
