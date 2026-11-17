using System;
using System.Collections.Generic;
using Landlord.Core;
using Landlord.Core.Commands;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;
using Landlord.Core.Timing;
using Landlord.Services.Timing;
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

        [SerializeField] private BalanceConfig _balanceConfig;
        [SerializeField] private bool _createUi = true;

        private FixedStepClock _clock;

        public BalanceData Balance { get; private set; }
        public Simulation Simulation { get; private set; }
        public GameState State { get; private set; }
        public GameScreen View { get; private set; }
        public ITimeService TimeService { get; private set; }

        /// <summary>Run time with sub-step precision: knock intervals (0.5 s) are finer than the 0.2 s logic step.</summary>
        public double Now => State.Run.Clock + _clock.Pending;

        /// <summary>Tests and the debug panel swap in a <see cref="MockTimeService"/>; frame time uses it from the next Update.</summary>
        public void UseTimeService(ITimeService time) => TimeService = time ?? throw new ArgumentNullException(nameof(time));

        private void Awake()
        {
            Application.targetFrameRate = ActiveFrameRate;
            if (TimeService == null) TimeService = new UnityTimeService();

            Balance = LoadBalance();
            Simulation = new Simulation(Balance);
            // Loading saves comes with S2-7; every launch is a new game for now.
            State = GameStateFactory.NewGame(Balance, TimeService.UtcNowTicks);
            _clock = new FixedStepClock();
        }

        private BalanceData LoadBalance()
        {
            if (_balanceConfig != null)
            {
                var errors = new List<string>();
                var data = _balanceConfig.Load(errors);
                if (errors.Count == 0) return data;
                Debug.LogError("[GameRoot] BalanceConfig has errors, falling back to the tuned preset:\n" + string.Join("\n", errors));
            }
            else
            {
                Debug.LogWarning("[GameRoot] No BalanceConfig assigned (Landlord ▸ Balance ▸ Import CSV); using the tuned preset.");
            }
            return BalancePresets.Tuned();
        }

        private void Start()
        {
            if (_createUi) View = GameScreen.Create(this, Camera.main);
        }

        private void Update()
        {
            var steps = _clock.Accumulate(TimeService.DeltaTime);
            for (var i = 0; i < steps; i++)
                Simulation.Advance(State, _clock.StepSeconds);
        }

        public KnockResult Knock() => KnockCommand.Execute(Balance, State, Now);

        public BuyResult BuyProperty(int type, BuyAmount amount) => BuyPropertyCommand.Execute(Balance, State, type, amount);

        public KnockUpgradeError BuyKnockUpgrade() => BuyKnockUpgradeCommand.Execute(Balance, State);

        public GroupUpgradeError BuyAutomation(int group) => BuyAutomationCommand.Execute(Balance, State, group);

        public GroupUpgradeError HireTaxStaff(int group) => HireTaxStaffCommand.Execute(Balance, State, group);
    }
}
