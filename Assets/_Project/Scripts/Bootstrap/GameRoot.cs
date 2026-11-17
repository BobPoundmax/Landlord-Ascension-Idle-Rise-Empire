using System;
using Landlord.Core;
using Landlord.Core.Commands;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;
using Landlord.Core.Timing;
using Landlord.UI;
using UnityEngine;

namespace Landlord.Bootstrap
{
    /// <summary>
    /// Composition root (08_Tech_Unity §2.1): the only MonoBehaviour with a game-logic Update loop.
    /// Systems, services and views get wired here by hand; no DI container.
    /// Implements <see cref="IGameSession"/>: the UI's only door to state and commands.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameRoot : MonoBehaviour, IGameSession
    {
        private const int ActiveFrameRate = 60;

        [SerializeField] private bool _createUi = true;

        private FixedStepClock _clock;

        public BalanceData Balance { get; private set; }
        public Simulation Simulation { get; private set; }
        public GameState State { get; private set; }
        public GameScreen View { get; private set; }

        /// <summary>Run time with sub-step precision: knock intervals (0.5 s) are finer than the 0.2 s logic step.</summary>
        public double Now => State.Run.Clock + _clock.Pending;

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

        private void Start()
        {
            if (_createUi) View = GameScreen.Create(this, Camera.main);
        }

        private void Update()
        {
            var steps = _clock.Accumulate(Time.unscaledDeltaTime);
            for (var i = 0; i < steps; i++)
                Simulation.Advance(State, _clock.StepSeconds);
        }

        public KnockResult Knock() => KnockCommand.Execute(Balance, State, Now);

        public BuyResult BuyProperty(int type, BuyAmount amount) => BuyPropertyCommand.Execute(Balance, State, type, amount);

        public KnockUpgradeError BuyKnockUpgrade() => BuyKnockUpgradeCommand.Execute(Balance, State);
    }
}
