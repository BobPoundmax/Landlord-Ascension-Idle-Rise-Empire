using System;
using System.Collections.Generic;
using Landlord.Core;
using Landlord.Core.Commands;
using Landlord.Core.Config;
using Landlord.Core.Save;
using Landlord.Core.State;
using Landlord.Core.Systems;
using Landlord.Core.Timing;
using Landlord.Services.Save;
using Landlord.Services.Timing;
using Landlord.UI;
using UnityEngine;

namespace Landlord.Bootstrap
{
    /// <summary>
    /// Composition root (08_Tech_Unity §2.1): the only MonoBehaviour with a game-logic Update loop.
    /// Systems, services and views get wired here by hand; no DI container.
    /// Implements <see cref="IGameSession"/>: the UI's only door to state and commands.
    ///
    /// Save cycle (08 §3, §4): load on start -> offline catch-up through Simulation.Advance -> "while you were away"
    /// if the absence was long; autosave every 30 s, on pause, focus loss and quit. Coming back from pause runs the
    /// same catch-up code as a cold start.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameRoot : MonoBehaviour, IGameSession
    {
        private const int ActiveFrameRate = 60;

        /// <summary>Tests set these before loading the scene (services are created in Awake).</summary>
        public static ISaveService SaveServiceOverride;
        public static ITimeService TimeServiceOverride;

        [SerializeField] private BalanceConfig _balanceConfig;
        [SerializeField] private bool _createUi = true;
        [Tooltip("Seconds between autosaves (08 §3).")]
        [SerializeField] private float _autosaveSeconds = 30;
        [Tooltip("Show the 'while you were away' screen after at least this long offline (06 §5).")]
        [SerializeField] private float _offlineReportMinSeconds = 30 * 60;

        private FixedStepClock _clock;
        private float _autosaveTimer;

        public BalanceData Balance { get; private set; }
        public Simulation Simulation { get; private set; }
        public GameState State { get; private set; }
        public GameScreen View { get; private set; }
        public ITimeService TimeService { get; private set; }
        public ISaveService SaveService { get; private set; }

        /// <summary>Last catch-up that is long enough to show; the screen consumes it.</summary>
        public OfflineReport PendingOfflineReport { get; private set; }

        /// <summary>Run time with sub-step precision: knock intervals (0.5 s) are finer than the 0.2 s logic step.</summary>
        public double Now => State.Run.Clock + _clock.Pending;

        /// <summary>Tests and the debug panel swap in a <see cref="MockTimeService"/>; frame time uses it from the next Update.</summary>
        public void UseTimeService(ITimeService time) => TimeService = time ?? throw new ArgumentNullException(nameof(time));

        private void Awake()
        {
            Application.targetFrameRate = ActiveFrameRate;
            TimeService = TimeServiceOverride ?? new UnityTimeService();
            SaveService = SaveServiceOverride ?? new FileSaveService(Application.persistentDataPath);

            Balance = LoadBalance();
            Simulation = new Simulation(Balance);
            _clock = new FixedStepClock();
            State = LoadOrCreate();
            CatchUpOffline();
        }

        private void Start()
        {
            if (_createUi) View = GameScreen.Create(this, Camera.main);
            ShowPendingOfflineReport();
        }

        private void Update()
        {
            var steps = _clock.Accumulate(TimeService.DeltaTime);
            for (var i = 0; i < steps; i++)
                Simulation.Advance(State, _clock.StepSeconds);

            _autosaveTimer += (float)TimeService.DeltaTime;
            if (_autosaveTimer >= _autosaveSeconds) Save();
        }

        private void OnApplicationPause(bool paused)
        {
            if (State == null) return;
            if (paused)
            {
                Save();
            }
            else
            {
                CatchUpOffline();
                ShowPendingOfflineReport();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && State != null) Save();
        }

        private void OnApplicationQuit()
        {
            if (State != null) Save();
        }

        // ------------------------------------------------------------------ save / load

        /// <summary>Writes the save now; time since this moment counts as offline on the next start.</summary>
        public void Save()
        {
            _autosaveTimer = 0;
            try
            {
                var now = TimeService.UtcNowTicks;
                // Never move the save clock back (08 §4.3): a clock set back must not create offline time later.
                if (now > State.LastSaveUtcTicks) State.LastSaveUtcTicks = now;
                SaveService.Save(SaveMapper.ToSave(State, Balance, State.LastSaveUtcTicks));
            }
            catch (Exception e)
            {
                Debug.LogError("[GameRoot] Save failed: " + e);
            }
        }

        /// <summary>Debug: wipe the save and start over (debug panel S2-11, Editor menu).</summary>
        public void ResetProgress()
        {
            SaveService.Delete();
            State = GameStateFactory.NewGame(Balance, TimeService.UtcNowTicks);
            PendingOfflineReport = null;
            Save();
        }

        private GameState LoadOrCreate()
        {
            try
            {
                if (SaveService.TryLoad(out var save, out var source, out var error))
                {
                    if (source == LoadSource.Backup)
                        Debug.LogWarning("[GameRoot] Main save unreadable, loaded the backup: " + error);
                    var warnings = new List<string>();
                    var state = SaveMapper.FromSave(save, Balance, warnings);
                    if (warnings.Count > 0) Debug.LogWarning("[GameRoot] Save fixed while loading:\n" + string.Join("\n", warnings));
                    return state;
                }
                if (error != null) Debug.LogError("[GameRoot] No readable save, starting a new game: " + error);
            }
            catch (Exception e)
            {
                Debug.LogError("[GameRoot] Loading failed, starting a new game: " + e);
            }
            return GameStateFactory.NewGame(Balance, TimeService.UtcNowTicks);
        }

        /// <summary>Simulates the time since the last save (cold start and resume share this, 08 §4.2).</summary>
        private void CatchUpOffline()
        {
            var seconds = OfflineTime.SecondsSince(State.LastSaveUtcTicks, TimeService.UtcNowTicks);
            if (seconds <= 0) return;

            var report = OfflineProgress.Apply(Simulation, State, seconds);
            _clock.Reset();
            if (seconds >= _offlineReportMinSeconds) PendingOfflineReport = report;
            Save();
        }

        private void ShowPendingOfflineReport()
        {
            if (PendingOfflineReport == null || View == null) return;
            View.ShowOfflineReport(PendingOfflineReport);
            PendingOfflineReport = null;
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

        // ------------------------------------------------------------------ IGameSession commands

        public KnockResult Knock() => KnockCommand.Execute(Balance, State, Now);

        public BuyResult BuyProperty(int type, BuyAmount amount) => BuyPropertyCommand.Execute(Balance, State, type, amount);

        public KnockUpgradeError BuyKnockUpgrade() => BuyKnockUpgradeCommand.Execute(Balance, State);

        public GroupUpgradeError BuyAutomation(int group) => BuyAutomationCommand.Execute(Balance, State, group);

        public GroupUpgradeError HireTaxStaff(int group) => HireTaxStaffCommand.Execute(Balance, State, group);
    }
}
