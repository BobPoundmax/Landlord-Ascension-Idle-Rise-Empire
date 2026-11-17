using System;
using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Commands
{
    public enum BuyAmount
    {
        One,
        Ten,
        /// <summary>As many as Cash allows (at least one).</summary>
        Max,
    }

    public enum BuyError
    {
        None,
        UnknownType,
        NotEnoughCash,
    }

    public readonly struct BuyResult
    {
        public BuyResult(BuyError error, int bought, double cost, double nextPrice)
        {
            Error = error;
            Bought = bought;
            Cost = cost;
            NextPrice = nextPrice;
        }

        public BuyError Error { get; }
        public bool Success => Error == BuyError.None;
        public int Bought { get; }
        /// <summary>Money spent (0 on failure).</summary>
        public double Cost { get; }
        /// <summary>Price of the next single unit after this command.</summary>
        public double NextPrice { get; }
    }

    /// <summary>
    /// Buy units of a property type (02 §6). x1 and x10 are all-or-nothing, like the buttons in the card:
    /// if Cash cannot pay for all of them, nothing is bought. Buying never takes Cash below zero
    /// (debt comes only from expenses and interest, 02 §3-§5).
    /// </summary>
    public static class BuyPropertyCommand
    {
        /// <summary>How many units the button would buy right now and for how much (UI preview, no state change).</summary>
        public static BuyResult Preview(BalanceData balance, GameState state, int type, BuyAmount amount)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (type < 0 || type >= balance.PropertyCount || type >= state.Run.Properties.Count)
                return new BuyResult(BuyError.UnknownType, 0, 0, 0);

            var def = balance.Properties[type];
            var owned = state.Run.Properties[type].Count;
            var cash = state.Run.Cash;

            int count;
            switch (amount)
            {
                case BuyAmount.One: count = 1; break;
                case BuyAmount.Ten: count = 10; break;
                case BuyAmount.Max: count = Math.Max(1, Formulas.MaxAffordable(def, balance.Economy, owned, cash)); break;
                default: throw new ArgumentOutOfRangeException(nameof(amount));
            }

            var cost = Formulas.Cost(def, balance.Economy, owned, count);
            if (!(cash >= cost))
                return new BuyResult(BuyError.NotEnoughCash, count, cost, Formulas.Cost(def, balance.Economy, owned));

            return new BuyResult(BuyError.None, count, cost, Formulas.Cost(def, balance.Economy, owned + count));
        }

        public static BuyResult Execute(BalanceData balance, GameState state, int type, BuyAmount amount)
        {
            var preview = Preview(balance, state, type, amount);
            if (!preview.Success)
                return new BuyResult(preview.Error, 0, 0, preview.NextPrice);

            var run = state.Run;
            var p = run.Properties[type];
            run.Cash -= preview.Cost;
            p.Count += preview.Bought;
            if (p.Count > p.PeakCount) p.PeakCount = p.Count;
            return preview;
        }
    }
}
