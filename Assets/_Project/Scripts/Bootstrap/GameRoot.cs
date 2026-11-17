using System;
using Landlord.Core;
using Landlord.Core.Commands;
using Landlord.Core.Systems;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Timing;
using UnityEngine;

namespace Landlord.Bootstrap
{
    /// <summary>
    /// Composition root (08_Tech_Unity §2.1): the only MonoBehaviour with an Update loop.
    /// Systems, services and views get wired here by hand; no DI container.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameRoot : MonoBehaviour
    {
        private const int ActiveFrameRate = 60;

        private FixedStepClock _clock;

        public BalanceData Balance { get; private set; }
        public Simulation Simulation { get; private set; }
        public GameState State { get; private set; }

        private void Awake()
        {
            Application.targetFrameRate = ActiveFrameRate;

            // Until BalanceConfig assets exist (S1-3) the built-in "tuned" preset is the balance source.
            Balance = BalancePresets.Tuned();
            var errors = Balance.Validate();
            if (errors.Count > 0)
                Debug.LogError("[GameRoot] Balance data is invalid:\n" + string.Join("\n", errors));

            Simulation = new Simulation(Balance);
            // Loading saves comes with S2-7; every launch is a new game for now.
            State = GameStateFactory.NewGame(Balance, DateTime.UtcNow.Ticks);
            _clock = new FixedStepClock();
        }

        /// <summary>Run time with sub-step precision: knock intervals (0.5 s) are finer than the 0.2 s logic step.</summary>
        public double Now => State.Run.Clock + _clock.Pending;

        /// <summary>Door tap from the UI.</summary>
        public KnockResult Knock() => KnockCommand.Execute(Balance, State, Now);

        private void Update()
        {
            var steps = _clock.Accumulate(Time.unscaledDeltaTime);
            for (var i = 0; i < steps; i++)
                Simulation.Advance(State, _clock.StepSeconds);
        }
    }
}
