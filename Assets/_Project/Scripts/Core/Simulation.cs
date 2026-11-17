using System;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;

namespace Landlord.Core
{
    public enum SimMode
    {
        /// <summary>Player is in the game: fixed steps of 0.2 s from GameRoot.</summary>
        Online,
        /// <summary>Catch-up after absence: chunks of 60 s, offline rules of 06 §3 (S2-9).</summary>
        Offline,
    }

    /// <summary>
    /// The single place where game time moves (08 §2.1, §4.1). Online play, offline catch-up and the
    /// balance simulator all call <see cref="Advance"/>; nothing else may change state over time.
    ///
    /// System order inside one step (fixed, keep this list in sync with the code):
    ///   1. Clock          RunState.Clock += dt
    ///   2. Expenses       maintenance from Cash for types working at the start of the step (ExpenseSystem)
    ///   3. Storage        rent ticks into storages / automation shares to Cash (StorageSystem; ladder in S2-4)
    ///   4. Debt           overdraft interest on what is left negative (DebtSystem)
    ///   5. Confiscation   grace timer and forced sales (S3-6)
    ///   6. Boosts         expire temporary boosts (S3-8)
    /// Expenses come before Storage so that a type which fills its storage during this step still pays
    /// for the step, exactly like Tools/BalanceSim (parity).
    /// </summary>
    public sealed class Simulation
    {
        public Simulation(BalanceData balance)
        {
            Balance = balance ?? throw new ArgumentNullException(nameof(balance));
        }

        public BalanceData Balance { get; }

        /// <param name="totals">Optional: accumulates what happened (offline report, simulator stats).</param>
        public void Advance(GameState state, double dt, SimMode mode = SimMode.Online, SimTotals totals = null)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (!(dt > 0) || double.IsInfinity(dt)) return;

            state.Run.Clock += dt;
            var maintenance = ExpenseSystem.Advance(Balance, state, dt);
            StorageSystem.Advance(Balance, state, dt, totals);
            var interest = DebtSystem.Advance(Balance, state, dt, mode);

            if (totals == null) return;
            totals.Seconds += dt;
            totals.Maintenance += maintenance;
            totals.Interest += interest;
        }

        /// <summary>Advances a long interval in chunks (offline catch-up, simulator). The last chunk may be shorter.</summary>
        public void AdvanceChunked(GameState state, double seconds, double chunk, SimMode mode, SimTotals totals = null)
        {
            if (!(chunk > 0)) throw new ArgumentOutOfRangeException(nameof(chunk));
            if (!(seconds > 0) || double.IsInfinity(seconds)) return;

            var steps = (long)Math.Floor(seconds / chunk);
            for (long i = 0; i < steps; i++) Advance(state, chunk, mode, totals);
            var rest = seconds - steps * chunk;
            if (rest > 1e-12) Advance(state, rest, mode, totals);
        }
    }
}
