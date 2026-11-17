using System;
using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Systems
{
    public enum KnockPhase
    {
        /// <summary>A storage had ticks: the knock collected rent (taxed, no fatigue).</summary>
        Rent,
        /// <summary>All storages empty: the tenant shook out the stash (untaxed, builds fatigue).</summary>
        Stash,
    }

    /// <summary>What one knock did: enough for popups ("+1.2K, tax -0.6K") and the operations log (02 §7).</summary>
    public readonly struct KnockResult
    {
        public KnockResult(KnockPhase phase, int type, int ticks, double gross, double tax, double persistence, bool exhausted)
        {
            Phase = phase;
            Type = type;
            Ticks = ticks;
            Gross = gross;
            Tax = tax;
            Persistence = persistence;
            Exhausted = exhausted;
        }

        public KnockPhase Phase { get; }
        /// <summary>Property type collected from (Rent), or -1 (Stash).</summary>
        public int Type { get; }
        /// <summary>Ticks taken from the storage (Rent), 0 for Stash.</summary>
        public int Ticks { get; }
        public double Gross { get; }
        public double Tax { get; }
        public double Net => Gross - Tax;
        /// <summary>Persistence multiplier used for this knock.</summary>
        public double Persistence { get; }
        /// <summary>The hand was resting during this knock.</summary>
        public bool Exhausted { get; }
    }

    /// <summary>
    /// Knocking on the tenant's door, the main tap (02 §2.2; D-036, D-041, D-042, D-046).
    ///
    /// Rent phase: while any storage has ticks, a knock takes floor(Persistence) ticks (1..5) from the storage
    /// closest to idle (most ticks; tie -> pricier type), taxed by its group. No fatigue.
    /// Stash phase: all storages empty -> KnockValue = (Base x Mult + Pct x Gross/s) x Persistence, no tax, builds fatigue.
    /// Persistence: +Step per knock when knocks are at most Interval apart, up to Max; a pause of ResetSeconds -> x1.
    /// Fatigue: grows by the streak time of stash knocks, decays at rest; at FatigueMax the hand is exhausted:
    /// persistence x1 for RestSeconds, and every stash knock during the rest restarts the timer.
    /// Rent knocks while exhausted collect with x1 and do not restart the timer.
    /// Online only; time is the run clock in seconds (fine-grained, between fixed steps).
    /// </summary>
    public static class KnockSystem
    {
        /// <summary>Base multiplier and Gross/s share from the hand upgrades bought.</summary>
        public static void UpgradeParts(BalanceData balance, KnockState knock, out double multiplier, out double grossPercent)
        {
            multiplier = 1;
            grossPercent = 0;
            var bought = Math.Min(knock.UpgradesBought, balance.Knock.Upgrades.Count);
            for (var i = 0; i < bought; i++)
            {
                var u = balance.Knock.Upgrades[i];
                if (u.Kind == KnockUpgradeKind.BaseMultiplier) multiplier *= u.Value;
                else grossPercent += u.Value;
            }
        }

        /// <summary>Stash value of one knock at persistence x1 (02 §2.2).</summary>
        public static double KnockValue(BalanceData balance, GameState state)
        {
            UpgradeParts(balance, state.Run.Knock, out var mult, out var pct);
            var value = balance.Knock.Base * mult;
            if (pct > 0) value += pct * IncomeSystem.GrossTotal(balance, state);
            return value;
        }

        public static bool IsExhausted(KnockState knock, double now) => now < knock.ExhaustedUntil;

        /// <summary>Persistence the next knock at <paramref name="now"/> would use (for UI and previews).</summary>
        public static double EffectivePersistence(BalanceData balance, KnockState knock, double now)
        {
            if (IsExhausted(knock, now)) return 1;
            return now - knock.LastKnockTime >= balance.Knock.PersistenceResetSeconds ? 1 : knock.Persistence;
        }

        /// <summary>Fatigue meter as the UI should show it at <paramref name="now"/> (decays during a pause).</summary>
        public static double EffectiveFatigue(BalanceData balance, KnockState knock, double now)
        {
            var gap = now - knock.LastKnockTime;
            if (gap < balance.Knock.PersistenceResetSeconds) return knock.Fatigue;
            return Math.Max(0, knock.Fatigue - balance.Knock.FatigueDecayPerSecond * gap);
        }

        /// <summary>Storage a rent knock takes from: most ticks, tie -> pricier (later) type; -1 when all are empty.</summary>
        public static int RentTarget(RunState run)
        {
            var best = -1;
            for (var i = 0; i < run.Properties.Count; i++)
            {
                var p = run.Properties[i];
                if (p.Count <= 0 || p.Ticks <= 0) continue;
                if (best < 0 || p.Ticks >= run.Properties[best].Ticks) best = i;
            }
            return best;
        }

        /// <summary>One knock at run time <paramref name="now"/>. Always succeeds.</summary>
        public static KnockResult Knock(BalanceData balance, GameState state, double now)
        {
            var cfg = balance.Knock;
            var knock = state.Run.Knock;
            if (now < knock.LastKnockTime) now = knock.LastKnockTime; // time never goes back

            var gap = now - knock.LastKnockTime;
            var exhausted = IsExhausted(knock, now);
            var streak = gap < cfg.PersistenceResetSeconds;

            if (!streak)
            {
                knock.Persistence = 1;
                knock.Fatigue = Math.Max(0, knock.Fatigue - cfg.FatigueDecayPerSecond * gap);
            }

            var persistence = exhausted ? 1 : knock.Persistence;
            KnockResult result;

            var target = RentTarget(state.Run);
            if (target >= 0)
            {
                result = CollectRent(balance, state, target, persistence, exhausted);
            }
            else
            {
                var gross = KnockValue(balance, state) * persistence;
                Treasury.Receive(state, gross);
                result = new KnockResult(KnockPhase.Stash, -1, 0, gross, 0, persistence, exhausted);

                if (exhausted)
                {
                    knock.ExhaustedUntil = now + cfg.FatigueRestSeconds; // "Ouch!": rest starts over
                }
                else if (streak)
                {
                    knock.Fatigue += gap;
                }
            }

            if (!exhausted && gap <= cfg.PersistenceIntervalSeconds)
                knock.Persistence = Math.Min(cfg.PersistenceMax, knock.Persistence + cfg.PersistenceStep);

            if (!exhausted && knock.Fatigue >= cfg.FatigueMax)
            {
                knock.ExhaustedUntil = now + cfg.FatigueRestSeconds;
                knock.Fatigue = 0;
                knock.Persistence = 1;
            }

            knock.LastKnockTime = now;
            return result;
        }

        private static KnockResult CollectRent(BalanceData balance, GameState state, int type, double persistence, bool exhausted)
        {
            var p = state.Run.Properties[type];
            var want = Math.Max(1, (int)Math.Floor(persistence + 1e-9));
            var take = Math.Min(want, p.Ticks);

            var gross = take == p.Ticks ? p.Storage : p.Storage * take / p.Ticks;
            p.Storage -= gross;
            p.Ticks -= take;
            if (p.Ticks == 0) p.Storage = 0;

            var tax = gross * TaxSystem.TaxRateOfType(balance, state, type);
            Treasury.Receive(state, gross - tax);
            return new KnockResult(KnockPhase.Rent, type, take, gross, tax, persistence, exhausted);
        }
    }
}
