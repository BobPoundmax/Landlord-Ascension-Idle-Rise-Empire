using System;
using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Systems
{
    /// <summary>
    /// Rent ticks and storages (02 §2.1, D-019, D-024).
    /// Each type pays a tick every TickPeriod seconds; the tick adds RentPerTick = Gross_type/s x Period
    /// (by income at the moment of the tick) to the storage. A storage holds at most MaxTicks ticks;
    /// a full storage idles: no ticks, no progress (and no maintenance, S2-1).
    /// Works with any dt: online steps of 0.2 s and offline chunks of 60 s give the same result.
    /// Automation ladder shares (D-045/D-047) plug in here in S2-4.
    /// </summary>
    public static class StorageSystem
    {
        private const double TickEpsilon = 1e-9;

        public static void Advance(BalanceData balance, GameState state, double dt)
        {
            if (!(dt > 0)) return;

            var run = state.Run;
            var maxTicks = balance.Economy.MaxTicks;
            var global = IncomeSystem.GlobalMultiplier(balance, state);

            for (var i = 0; i < balance.PropertyCount; i++)
            {
                var p = run.Properties[i];
                if (p.Count <= 0) continue;
                if (p.Ticks >= maxTicks)
                {
                    p.TickProgress = 0;
                    continue;
                }

                var period = balance.Properties[i].TickPeriod;
                p.TickProgress += dt;
                // Epsilon: 50 steps of 0.2 s sum to 9.9999999... and must still pay the 10 s tick.
                var due = (int)Math.Min(Math.Floor(p.TickProgress / period + TickEpsilon), maxTicks - p.Ticks);
                if (due <= 0) continue;

                var rentPerTick = IncomeSystem.GrossOfType(balance, run, i, global) * period;
                p.Storage += rentPerTick * due;
                p.Ticks += due;
                p.TickProgress -= due * period;
                if (p.Ticks >= maxTicks) p.TickProgress = 0;
            }

            var gross = IncomeSystem.GrossTotal(balance, state);
            if (gross > run.PeakGross) run.PeakGross = gross;
        }

        public static bool IsIdle(BalanceData balance, RunState run, int type) =>
            run.Properties[type].Count > 0 && run.Properties[type].Ticks >= balance.Economy.MaxTicks;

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
