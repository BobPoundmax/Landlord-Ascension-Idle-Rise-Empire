using System;
using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Systems
{
    /// <summary>
    /// Overdraft interest (02 §5.1). With Cash below zero, Debt = -Cash grows by
    ///   rate/min = clamp(r0 x (1 + Debt / H), r0, rMax),  H = Gross/s x 3600 (hourly gross),
    /// so the more unpaid debt, the faster it grows. Interest compounds continuously over each step,
    /// like Tools/BalanceSim (Debt x (1 + rate)^(dt / 60)), which keeps steps of 0.2 s and 60 s close.
    /// Offline the rate stays at r0 without progression (06 §3 rule 3).
    /// Any income repays the debt first because it simply raises Cash (Treasury).
    /// </summary>
    public static class DebtSystem
    {
        /// <summary>Hourly gross H; tiny but positive when nothing is owned, so the rate hits rMax.</summary>
        public static double HourlyGross(BalanceData balance, GameState state) =>
            Math.Max(IncomeSystem.GrossTotal(balance, state) * 3600, 1e-9);

        /// <summary>Interest per minute at the current debt (0 when not in debt).</summary>
        public static double RatePerMinute(BalanceData balance, GameState state, SimMode mode = SimMode.Online)
        {
            var debt = state.Run.Debt;
            if (!(debt > 0)) return 0;
            var d = balance.Debt;
            if (mode == SimMode.Offline) return d.RateMinPerMinute;
            var progressive = d.RateMinPerMinute * (1 + debt / HourlyGross(balance, state));
            return Math.Min(d.RateMaxPerMinute, Math.Max(d.RateMinPerMinute, progressive));
        }

        /// <summary>Debt in hours of gross income (UI and confiscation threshold, 02 §5.3).</summary>
        public static double DebtInHours(BalanceData balance, GameState state) =>
            state.Run.Debt / HourlyGross(balance, state);

        /// <summary>Adds interest for <paramref name="dt"/> seconds; returns the interest charged.</summary>
        public static double Advance(BalanceData balance, GameState state, double dt, SimMode mode)
        {
            if (!(dt > 0)) return 0;
            var debt = state.Run.Debt;
            if (!(debt > 0)) return 0;

            var rate = RatePerMinute(balance, state, mode);
            var grown = debt * Math.Pow(1 + rate, dt / balance.Debt.InterestPeriodSeconds);
            state.Run.Cash = -grown;
            return grown - debt;
        }
    }
}
