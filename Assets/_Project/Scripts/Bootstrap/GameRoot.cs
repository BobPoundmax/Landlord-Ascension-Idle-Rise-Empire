using System;
using System.Collections.Generic;
using Landlord.Core;
using Landlord.Core.Commands;
using Landlord.Core.Config;
using Landlord.Core.Events;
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
    public sealed class GameRoot : MonoBehaviour, IGameSession, IDebugControls
    {
        private const int ActiveFrameRate = 60;
        private const float DebugFastSpeed = 10f;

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

        /// <summary>Sim time multiplier (debug panel ×10). Always 1 outside Development / Editor builds.</summary>
        public float SpeedScale { get; private set; } = 1f;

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
            var dt = TimeService.DeltaTime * SpeedScale;
            var steps = _clock.Accumulate(dt);
            for (var i = 0; i < steps; i++)
                Simulation.Advance(State, _clock.StepSeconds);

            // Autosave stays on wall-clock so ×10 speed does not spam the disk.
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
            SpeedScale = 1f;
            _clock.Reset();
            Save();
            View?.CloseOfflineReport();
            View?.CloseBooks();
            View?.Refresh();
        }

        // ------------------------------------------------------------------ IDebugControls (S2-11)

        public void ToggleSpeed() => SpeedScale = SpeedScale > 1.5f ? 1f : DebugFastSpeed;

        public void DebugAddCash(double amount) => State.Run.Cash += amount;

        /// <summary>Runs the same offline catch-up path as a long absence, then shows the report when long enough.</summary>
        public void DebugSkipHours(double hours)
        {
            var seconds = Math.Max(0, hours) * 3600;
            var report = OfflineProgress.Apply(Simulation, State, seconds);
            _clock.Reset();
            Save();
            if (seconds >= _offlineReportMinSeconds && View != null)
                View.ShowOfflineReport(report);
        }

        public string DebugExportSave()
        {
            Save();
            return SaveSerializer.ToExportString(SaveMapper.ToSave(State, Balance, State.LastSaveUtcTicks));
        }

        public bool DebugImportSave(string text, out string error)
        {
            try
            {
                var save = SaveSerializer.FromExportString(text);
                var warnings = new List<string>();
                State = SaveMapper.FromSave(save, Balance, warnings);
                PendingOfflineReport = null;
                _clock.Reset();
                Save();
                View?.CloseOfflineReport();
                View?.Refresh();
                error = null;
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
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

        public KnockResult Knock()
        {
            var r = KnockCommand.Execute(Balance, State, Now);
            if (r.Gross > 0)
            {
                if (r.Phase == KnockPhase.Rent)
                    State.Ledger.Record(Now, LedgerKind.KnockRent,
                        Balance.Properties[r.Type].Name + " rent", r.Net, r.Tax);
                else
                    State.Ledger.Record(Now, LedgerKind.KnockStash, "stash", r.Net);
            }
            return r;
        }

        public BuyResult BuyProperty(int type, BuyAmount amount)
        {
            var r = BuyPropertyCommand.Execute(Balance, State, type, amount);
            if (r.Success)
                State.Ledger.Record(Now, LedgerKind.BuyProperty,
                    $"buy {Balance.Properties[type].Name} x{r.Bought}", -r.Cost);
            return r;
        }

        public TierError BuyTier(int type)
        {
            var err = BuyTierCommand.CanBuy(Balance, State, type, out var cost);
            if (err != TierError.None) return err;
            err = BuyTierCommand.Execute(Balance, State, type);
            if (err == TierError.None)
                State.Ledger.Record(Now, LedgerKind.BuyTier, Balance.Properties[type].Name + " tier", -cost);
            return err;
        }

        public KnockUpgradeError BuyKnockUpgrade()
        {
            var next = BuyKnockUpgradeCommand.Next(Balance, State);
            var err = BuyKnockUpgradeCommand.Execute(Balance, State);
            if (err == KnockUpgradeError.None && next != null)
                State.Ledger.Record(Now, LedgerKind.BuyHand, "hand " + next.Id, -next.Cost);
            return err;
        }

        public GroupUpgradeError BuyAutomation(int group)
        {
            var step = BuyAutomationCommand.Next(Balance, State, group);
            var err = BuyAutomationCommand.CanBuy(Balance, State, group, out var cost);
            if (err != GroupUpgradeError.None) return err;
            err = BuyAutomationCommand.Execute(Balance, State, group);
            if (err == GroupUpgradeError.None && step != null)
                State.Ledger.Record(Now, LedgerKind.BuyAutomation,
                    Balance.Groups[group].Name + " " + step.Id, -cost);
            return err;
        }

        public GroupUpgradeError HireTaxStaff(int group)
        {
            var slot = HireTaxStaffCommand.Next(Balance, State, group);
            var err = HireTaxStaffCommand.CanHire(Balance, State, group, out var cost);
            if (err != GroupUpgradeError.None) return err;
            err = HireTaxStaffCommand.Execute(Balance, State, group);
            if (err == GroupUpgradeError.None && slot != null)
                State.Ledger.Record(Now, LedgerKind.HireStaff,
                    Balance.Groups[group].Name + " " + slot.Id, -cost);
            return err;
        }
    }
}
