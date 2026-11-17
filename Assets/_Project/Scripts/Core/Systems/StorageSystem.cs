using System;
using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Systems
{
    /// <summary>
    /// Rent ticks and storages (02 §2.1, D-019, D-024), with the automation ladder (D-045, D-047).
    /// Each type pays a tick every TickPeriod seconds; a tick is worth RentPerTick = Gross_type/s x Period
    /// at the moment of the tick.
    /// No automation: the tick goes to the storage. A storage holds at most MaxTicks ticks; a full storage
    /// idles: no ticks, no progress (and no maintenance).
    /// Automation step with share S (bouncer 1 of 2, collector 3 of 4, agent 9 of 10, manager every tick):
    /// a carry counter sends exactly that share of ticks straight to Cash (taxed by the group), the rest go
    /// to the storage as whole ticks; ticks over MaxTicks are lost. Automated types never idle.
    /// Works with any dt: online steps of 0.2 s and offline chunks of 60 s give the same result.
    /// </summary>
    public static class StorageSystem
    {
        private const double TickEpsilon = 1e-9;

        public static void Advance(BalanceData balance, GameState state, double dt, SimTotals totals = null)
        {
            if (!(dt > 0)) return;

            var run = state.Run;
            var maxTicks = balance.Economy.MaxTicks;
            var global = IncomeSystem.GlobalMultiplier(balance, state);

            for (var i = 0; i < balance.PropertyCount; i++)
            {
                var p = run.Properties[i];
                if (p.Count <= 0) continue;

                var share = AutomationShare(balance, run, i);
                var period = balance.Properties[i].TickPeriod;

                if (share <= 0)
                {
                    if (p.Ticks >= maxTicks)
                    {
                        p.TickProgress = 0;
                        continue;
                    }

                    p.TickProgress += dt;
                    // Epsilon: 50 steps of 0.2 s sum to 9.9999999... and must still pay the 10 s tick.
                    var due = (int)Math.Min(Math.Floor(p.TickProgress / period + TickEpsilon), maxTicks - p.Ticks);
                    if (due <= 0) continue;

                    p.Storage += IncomeSystem.GrossOfType(balance, run, i, global) * period * due;
                    p.Ticks += due;
                    p.TickProgress -= due * period;
                    if (p.Ticks >= maxTicks) p.TickProgress = 0;
                }
                else
                {
                    p.TickProgress += dt;
                    var due = (int)Math.Floor(p.TickProgress / period + TickEpsilon);
                    if (due <= 0) continue;
                    p.TickProgress -= due * period;

                    var rentPerTick = IncomeSystem.GrossOfType(balance, run, i, global) * period;
                    var toCash = 0;
                    for (var k = 0; k < due; k++)
                    {
                        p.AutomationCarry += share;
                        if (p.AutomationCarry >= 1 - TickEpsilon)
                        {
                            p.AutomationCarry -= 1;
                            toCash++;
                        }
                        else if (p.Ticks < maxTicks)
                        {
                            p.Storage += rentPerTick;
                            p.Ticks++;
                        }
                        else if (totals != null)
                        {
                            totals.LostToFullStorage += rentPerTick; // the tenants pay the neighbour
                        }
                    }

                    if (toCash > 0)
                    {
                        var gross = rentPerTick * toCash;
                        var tax = gross * TaxSystem.TaxRateOfType(balance, state, i);
                        Treasury.Receive(state, gross - tax);
                        if (totals != null)
                        {
                            totals.AutoCollectedGross += gross;
                            totals.AutoCollectedTax += tax;
                        }
                    }
                }
            }

            var total = IncomeSystem.GrossTotal(balance, state);
            if (total > run.PeakGross) run.PeakGross = total;
        }

        /// <summary>Share of ticks the group's automation step sends to Cash (0 = none, 1 = manager).</summary>
        public static double AutomationShare(BalanceData balance, RunState run, int type) =>
            AutomationShareOfStage(balance, run.Groups[balance.Properties[type].GroupIndex].AutomationStage);

        /// <summary>Share for a ladder stage: 0 = none, 1..N = BalanceData.Automation[stage - 1].</summary>
        public static double AutomationShareOfStage(BalanceData balance, int stage)
        {
            if (stage <= 0 || balance.Automation.Count == 0) return 0;
            return balance.Automation[Math.Min(stage, balance.Automation.Count) - 1].Share;
        }

        public static bool IsIdle(BalanceData balance, RunState run, int type) =>
            run.Properties[type].Count > 0 && run.Properties[type].Ticks >= balance.Economy.MaxTicks
            && AutomationShare(balance, run, type) <= 0;

        /// <summary>Seconds until the storage is full (0 when idle or not owned).</summary>
        public static double SecondsUntilFull(BalanceData balance, RunState run, int type)
        {
            var p = run.Properties[type];
            if (p.Count <= 0) return 0;
            var left = balance.Economy.MaxTicks - p.Ticks;
            if (left <= 0) return 0;
            return left * balance.Properties[type].TickPeriod - p.TickProgress;
        }

        /// <summary>Total uncollected money in all storages, before tax.</summary>
        public static double TotalStored(RunState run)
        {
            var total = 0.0;
            foreach (var p in run.Properties) total += p.Storage;
            return total;
        }
    }
}
