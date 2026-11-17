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
    ///   2. Storage        rent ticks into storages / automation shares to Cash (StorageSystem; ladder in S2-4)
    ///   3. Expenses       maintenance from Cash (S2-1)
    ///   4. Debt           overdraft interest (S2-3)
    ///   5. Confiscation   grace timer and forced sales (S3-6)
    ///   6. Boosts         expire temporary boosts (S3-8)
    /// Income is computed at the start of the step, so a step never sees half-applied effects.
    /// </summary>
    public sealed class Simulation
    {
        public Simulation(BalanceData balance)
        {
            Balance = balance ?? throw new ArgumentNullException(nameof(balance));
        }

        public BalanceData Balance { get; }

        public void Advance(GameState state, double dt, SimMode mode = SimMode.Online)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (!(dt > 0) || double.IsInfinity(dt)) return;

            state.Run.Clock += dt;
            StorageSystem.Advance(Balance, state, dt);
        }

        /// <summary>Advances a long interval in chunks (offline catch-up, simulator). The last chunk may be shorter.</summary>
        public void AdvanceChunked(GameState state, double seconds, double chunk, SimMode mode)
        {
            if (!(chunk > 0)) throw new ArgumentOutOfRangeException(nameof(chunk));
            if (!(seconds > 0) || double.IsInfinity(seconds)) return;

            var steps = (long)Math.Floor(seconds / chunk);
            for (long i = 0; i < steps; i++) Advance(state, chunk, mode);
            var rest = seconds - steps * chunk;
            if (rest > 1e-12) Advance(state, rest, mode);
        }
    }
}
