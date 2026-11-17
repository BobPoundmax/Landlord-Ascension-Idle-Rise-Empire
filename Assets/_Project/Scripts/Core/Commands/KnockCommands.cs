using System;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;

namespace Landlord.Core.Commands
{
    /// <summary>Player taps the door (02 §2.2). <paramref name="now"/> is run time with sub-step precision.</summary>
    public static class KnockCommand
    {
        public static KnockResult Execute(BalanceData balance, GameState state, double now)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (state == null) throw new ArgumentNullException(nameof(state));
            return KnockSystem.Knock(balance, state, now);
        }
    }

    public enum KnockUpgradeError
    {
        None,
        AllBought,
        NotEnoughCash,
    }

    /// <summary>Buys the next hand upgrade (02 §2.2 table). Upgrades go strictly in order.</summary>
    public static class BuyKnockUpgradeCommand
    {
        /// <summary>The next upgrade or null when all are bought.</summary>
        public static KnockUpgradeDef Next(BalanceData balance, GameState state)
        {
            var bought = state.Run.Knock.UpgradesBought;
            return bought < balance.Knock.Upgrades.Count ? balance.Knock.Upgrades[bought] : null;
        }

        public static KnockUpgradeError CanBuy(BalanceData balance, GameState state)
        {
            var next = Next(balance, state);
            if (next == null) return KnockUpgradeError.AllBought;
            return state.Run.Cash >= next.Cost ? KnockUpgradeError.None : KnockUpgradeError.NotEnoughCash;
        }

        public static KnockUpgradeError Execute(BalanceData balance, GameState state)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (state == null) throw new ArgumentNullException(nameof(state));

            var error = CanBuy(balance, state);
            if (error != KnockUpgradeError.None) return error;

            state.Run.Cash -= Next(balance, state).Cost;
            state.Run.Knock.UpgradesBought++;
            return KnockUpgradeError.None;
        }
    }
}
