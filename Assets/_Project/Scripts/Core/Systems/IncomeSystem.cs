using System;
using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Systems
{
    /// <summary>
    /// Gross income "on paper" (02 §2). Read-only queries: nothing here changes state.
    /// Gross_type/s = BaseRent x Count x TierMult x PrestigeMult x BoostMult.
    /// </summary>
    public static class IncomeSystem
    {
        /// <summary>Rent per second of one unit with its tier upgrades (no prestige, no boosts). Also the basis of maintenance.</summary>
        public static double UnitRent(BalanceData balance, RunState run, int type)
        {
            var rent = balance.Properties[type].BaseRent;
            var bought = Math.Min(run.Properties[type].TiersBought, balance.Tiers.Count);
            for (var t = 0; t < bought; t++) rent *= balance.Tiers[t].IncomeMultiplier;
            return rent;
        }

        /// <summary>Philanthropist Status points: cbrt(RecordDonation / StatusDivisor), floored (03 §3.1).</summary>
        public static int StatusPoints(BalanceData balance, MetaState meta)
        {
            if (!(meta.RecordDonation > 0)) return 0;
            // +1e-9 keeps exact cubes (e.g. 8 -> 2) from flooring to the integer below.
            return (int)Math.Floor(Math.Pow(meta.RecordDonation / balance.Prestige.StatusDivisor, 1.0 / 3.0) + 1e-9);
        }

        /// <summary>StatusMult = 1 + IncomePerStatusPoint x floor(StatusPoints) (03 §3.1).</summary>
        public static double PrestigeMultiplier(BalanceData balance, MetaState meta) =>
            1 + balance.Prestige.IncomePerStatusPoint * StatusPoints(balance, meta);

        /// <summary>
        /// Product of temporary boosts, capped at Economy.BoostCap. Boosts arrive with BoostSystem (S3-8); until then x1.
        /// </summary>
        public static double BoostMultiplier(BalanceData balance, RunState run) => Math.Min(balance.Economy.BoostCap, 1.0);

        /// <summary>Multiplier shared by all types: prestige x boosts.</summary>
        public static double GlobalMultiplier(BalanceData balance, GameState state) =>
            PrestigeMultiplier(balance, state.Meta) * BoostMultiplier(balance, state.Run);

        public static double GrossOfType(BalanceData balance, GameState state, int type) =>
            GrossOfType(balance, state.Run, type, GlobalMultiplier(balance, state));

        public static double GrossOfType(BalanceData balance, RunState run, int type, double globalMultiplier)
        {
            var count = run.Properties[type].Count;
            if (count <= 0) return 0;
            return UnitRent(balance, run, type) * count * globalMultiplier;
        }

        /// <summary>Total gross per second of all owned types, including idle ones (it is "on paper").</summary>
        public static double GrossTotal(BalanceData balance, GameState state)
        {
            var global = GlobalMultiplier(balance, state);
            var total = 0.0;
            for (var i = 0; i < balance.PropertyCount; i++)
                total += GrossOfType(balance, state.Run, i, global);
            return total;
        }

        public static double GrossOfGroup(BalanceData balance, GameState state, int group)
        {
            var global = GlobalMultiplier(balance, state);
            var total = 0.0;
            foreach (var i in balance.PropertiesInGroup(group))
                total += GrossOfType(balance, state.Run, i, global);
            return total;
        }
    }
}
