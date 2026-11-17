using System;
using Landlord.Core.State;
using Landlord.Core.Systems;

namespace Landlord.Core
{
    /// <summary>Everything the "while you were away" screen shows (06 §5).</summary>
    public sealed class OfflineReport
    {
        public double Seconds;
        public double CashBefore;
        public double CashAfter;
        public double StoredBefore;
        public double StoredAfter;
        /// <summary>Storages full at the end (idle types without automation).</summary>
        public int FullStorages;
        public SimTotals Totals = new SimTotals();

        public double CashChange => CashAfter - CashBefore;
        public double StoredGained => StoredAfter - StoredBefore;
        public bool EndedInDebt => CashAfter < 0;
    }

    /// <summary>
    /// Offline catch-up (08 §4.1): the absence runs through the same <see cref="Simulation.Advance"/> in chunks
    /// (60 s by default) with <see cref="SimMode.Offline"/>: interest at r0 (06 §3). Types without automation fill
    /// their storages and idle; automated types work the whole time (D-020). Duration guards (clock set back,
    /// 7-day cap) live in the time service (OfflineTime.SecondsSince).
    /// Still to come here: confiscation moratorium and grace after login (S3-6).
    /// </summary>
    public static class OfflineProgress
    {
        public const double DefaultChunkSeconds = 60;

        public static OfflineReport Apply(Simulation simulation, GameState state, double seconds, double chunk = DefaultChunkSeconds)
        {
            if (simulation == null) throw new ArgumentNullException(nameof(simulation));
            if (state == null) throw new ArgumentNullException(nameof(state));

            var report = new OfflineReport
            {
                Seconds = Math.Max(0, seconds),
                CashBefore = state.Run.Cash,
                StoredBefore = StorageSystem.TotalStored(state.Run),
            };

            if (report.Seconds > 0)
                simulation.AdvanceChunked(state, report.Seconds, chunk, SimMode.Offline, report.Totals);

            report.CashAfter = state.Run.Cash;
            report.StoredAfter = StorageSystem.TotalStored(state.Run);
            for (var i = 0; i < state.Run.Properties.Count; i++)
                if (StorageSystem.IsIdle(simulation.Balance, state.Run, i)) report.FullStorages++;
            return report;
        }
    }
}
