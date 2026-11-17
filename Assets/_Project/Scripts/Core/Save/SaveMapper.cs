using System;
using System.Collections.Generic;
using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Save
{
    /// <summary>GameState &lt;-&gt; SaveData. Loading is defensive: unknown ids are skipped, values clamped to the balance.</summary>
    public static class SaveMapper
    {
        public static SaveData ToSave(GameState state, BalanceData balance, long savedAtUtcTicks)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (balance == null) throw new ArgumentNullException(nameof(balance));

            var m = state.Meta;
            var r = state.Run;
            var save = new SaveData
            {
                SavedAtUtcTicks = savedAtUtcTicks,
                Meta = new MetaSave
                {
                    LifetimeEarned = m.LifetimeEarned,
                    ReputationGranted = m.ReputationGranted,
                    ReputationUnspent = m.ReputationUnspent,
                    RecordDonation = m.RecordDonation,
                    DonationCount = m.DonationCount,
                    PeakGrossLastRun = m.PeakGrossLastRun,
                    AdStreakDays = m.AdStreakDays,
                    TaxBundleCut = m.TaxBundleCut,
                },
                Run = new RunSave
                {
                    Cash = r.Cash,
                    RunEarned = r.RunEarned,
                    Clock = r.Clock,
                    PeakGross = r.PeakGross,
                    Knock = new KnockSave
                    {
                        UpgradesBought = r.Knock.UpgradesBought,
                        Persistence = r.Knock.Persistence,
                        Fatigue = r.Knock.Fatigue,
                        LastKnockTime = r.Knock.LastKnockTime,
                        ExhaustedUntil = r.Knock.ExhaustedUntil,
                    },
                },
            };

            for (var i = 0; i < r.Properties.Count && i < balance.PropertyCount; i++)
            {
                var p = r.Properties[i];
                save.Run.Properties.Add(new PropertySave
                {
                    Id = balance.Properties[i].Id,
                    Count = p.Count,
                    TiersBought = p.TiersBought,
                    Storage = p.Storage,
                    Ticks = p.Ticks,
                    TickProgress = p.TickProgress,
                    AutomationCarry = p.AutomationCarry,
                    PeakCount = p.PeakCount,
                });
            }

            for (var g = 0; g < r.Groups.Count && g < balance.GroupCount; g++)
                save.Run.Groups.Add(new GroupSave
                {
                    Id = balance.Groups[g].Id,
                    AutomationStage = r.Groups[g].AutomationStage,
                    StaffHired = r.Groups[g].StaffHired,
                });

            return save;
        }

        /// <summary>Builds a GameState from a save. Problems that were fixed while loading go to <paramref name="warnings"/>.</summary>
        public static GameState FromSave(SaveData save, BalanceData balance, List<string> warnings = null)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            warnings = warnings ?? new List<string>();

            var state = GameStateFactory.NewGame(balance, save.SavedAtUtcTicks);
            var meta = save.Meta ?? new MetaSave();
            state.Meta = new MetaState
            {
                LifetimeEarned = Finite(meta.LifetimeEarned),
                ReputationGranted = Math.Max(0, meta.ReputationGranted),
                ReputationUnspent = Math.Max(0, meta.ReputationUnspent),
                RecordDonation = Finite(meta.RecordDonation),
                DonationCount = Math.Max(0, meta.DonationCount),
                PeakGrossLastRun = Finite(meta.PeakGrossLastRun),
                AdStreakDays = Math.Max(0, meta.AdStreakDays),
                TaxBundleCut = Finite(meta.TaxBundleCut),
            };

            var runSave = save.Run ?? new RunSave();
            var run = state.Run;
            run.Cash = Finite(runSave.Cash);
            run.RunEarned = Finite(runSave.RunEarned);
            run.Clock = Math.Max(0, Finite(runSave.Clock));
            run.PeakGross = Finite(runSave.PeakGross);

            var k = runSave.Knock ?? new KnockSave();
            run.Knock.UpgradesBought = Clamp(k.UpgradesBought, 0, balance.Knock.Upgrades.Count);
            run.Knock.Persistence = Math.Min(Math.Max(1, Finite(k.Persistence)), balance.Knock.PersistenceMax);
            run.Knock.Fatigue = Math.Max(0, Finite(k.Fatigue));
            run.Knock.LastKnockTime = Finite(k.LastKnockTime, TimeConstants.Never);
            run.Knock.ExhaustedUntil = Finite(k.ExhaustedUntil, TimeConstants.Never);

            if (runSave.Properties != null)
            {
                // The saved list replaces the factory's starting layout (the iron-floor box is in it too).
                foreach (var p in run.Properties) p.Count = p.PeakCount = 0;
                foreach (var ps in runSave.Properties)
                {
                    var i = ps == null ? -1 : balance.IndexOfProperty(ps.Id);
                    if (i < 0)
                    {
                        warnings.Add($"Unknown property '{ps?.Id}' skipped");
                        continue;
                    }
                    var p = run.Properties[i];
                    p.Count = Math.Max(0, ps.Count);
                    p.TiersBought = Clamp(ps.TiersBought, 0, balance.Tiers.Count);
                    p.Ticks = Clamp(ps.Ticks, 0, balance.Economy.MaxTicks);
                    p.Storage = p.Ticks > 0 ? Math.Max(0, Finite(ps.Storage)) : 0;
                    p.TickProgress = Math.Max(0, Finite(ps.TickProgress));
                    p.AutomationCarry = Math.Min(Math.Max(0, Finite(ps.AutomationCarry)), 1);
                    p.PeakCount = Math.Max(p.Count, ps.PeakCount);
                }

                var floor = run.Properties[GameStateFactory.IronFloorIndex];
                if (floor.Count < 1)
                {
                    floor.Count = 1; // 06 §4: the first box is never lost
                    floor.PeakCount = Math.Max(floor.PeakCount, 1);
                    warnings.Add("Iron-floor box restored");
                }
            }

            if (runSave.Groups != null)
                foreach (var gs in runSave.Groups)
                {
                    var g = gs == null ? -1 : balance.Groups.FindIndex(x => x.Id == gs.Id);
                    if (g < 0)
                    {
                        warnings.Add($"Unknown group '{gs?.Id}' skipped");
                        continue;
                    }
                    run.Groups[g].AutomationStage = Clamp(gs.AutomationStage, 0, balance.Automation.Count);
                    run.Groups[g].StaffHired = Clamp(gs.StaffHired, 0, balance.TaxStaff.Count);
                }

            return state;
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        private static double Finite(double v, double fallback = 0) =>
            double.IsNaN(v) || double.IsInfinity(v) ? fallback : v;
    }
}
