using System;
using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Commands
{
    public enum TierError
    {
        None,
        UnknownType,
        AllBought,
        /// <summary>Not enough units for the next tier's threshold.</summary>
        Locked,
        NotEnoughCash,
    }

    /// <summary>
    /// Buys the next tier upgrade of a type (04 §2): unlocked at the threshold count, x2 income of the type.
    /// Tiers stay bought even if the count later drops below the threshold (D-027).
    /// </summary>
    public static class BuyTierCommand
    {
        /// <summary>The next tier of the type or null when all are bought.</summary>
        public static TierDef Next(BalanceData balance, GameState state, int type)
        {
            var bought = state.Run.Properties[type].TiersBought;
            return bought < balance.Tiers.Count ? balance.Tiers[bought] : null;
        }

        public static TierError CanBuy(BalanceData balance, GameState state, int type, out double cost)
        {
            cost = 0;
            if (type < 0 || type >= balance.PropertyCount) return TierError.UnknownType;
            var next = Next(balance, state, type);
            if (next == null) return TierError.AllBought;
            cost = Formulas.TierCost(balance.Properties[type], next);
            if (state.Run.Properties[type].Count < next.Threshold) return TierError.Locked;
            return state.Run.Cash >= cost ? TierError.None : TierError.NotEnoughCash;
        }

        public static TierError Execute(BalanceData balance, GameState state, int type)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (state == null) throw new ArgumentNullException(nameof(state));

            var error = CanBuy(balance, state, type, out var cost);
            if (error != TierError.None) return error;

            state.Run.Cash -= cost;
            state.Run.Properties[type].TiersBought++;
            return TierError.None;
        }
    }
}
