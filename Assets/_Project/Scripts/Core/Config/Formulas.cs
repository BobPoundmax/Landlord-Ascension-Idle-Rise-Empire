using System;

namespace Landlord.Core.Config
{
    /// <summary>
    /// Pure price formulas (02 §6, 04 §2-§3). No state: callers pass counts and defs.
    /// </summary>
    public static class Formulas
    {
        /// <summary>Price of the next unit when <paramref name="owned"/> units are owned: BaseCost x growth^n.</summary>
        public static double Cost(double baseCost, double growth, int owned)
        {
            if (owned < 0) throw new ArgumentOutOfRangeException(nameof(owned));
            return baseCost * Math.Pow(growth, owned);
        }

        /// <summary>Price of <paramref name="amount"/> units bought at once: BaseCost x g^n x (g^k - 1) / (g - 1).</summary>
        public static double Cost(double baseCost, double growth, int owned, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (amount == 0) return 0;
            return Cost(baseCost, growth, owned) * (Math.Pow(growth, amount) - 1) / (growth - 1);
        }

        /// <summary>How many units <paramref name="cash"/> buys at most (the "xMax" button).</summary>
        public static int MaxAffordable(double baseCost, double growth, int owned, double cash)
        {
            if (!(cash > 0)) return 0;
            var next = Cost(baseCost, growth, owned);
            if (next > cash) return 0;

            var estimate = Math.Log(1 + cash * (growth - 1) / next) / Math.Log(growth);
            var k = estimate >= int.MaxValue ? int.MaxValue - 1 : (int)Math.Floor(estimate);

            // The closed form can be off by one because of floating point: settle on the exact boundary.
            while (k > 0 && Cost(baseCost, growth, owned, k) > cash) k--;
            while (k < int.MaxValue - 1 && Cost(baseCost, growth, owned, k + 1) <= cash) k++;
            return k;
        }

        /// <summary>
        /// Money for selling one unit when <paramref name="owned"/> are owned: share x price of the last unit, Cost(n-1).
        /// Manual sale 75%, confiscation 50% (D-026).
        /// </summary>
        public static double SellPrice(double baseCost, double growth, int owned, double share)
        {
            if (owned <= 0) return 0;
            return share * Cost(baseCost, growth, owned - 1);
        }

        public static double Cost(PropertyDef p, EconomyDef e, int owned) => Cost(p.BaseCost, e.CostGrowth, owned);

        public static double Cost(PropertyDef p, EconomyDef e, int owned, int amount) =>
            Cost(p.BaseCost, e.CostGrowth, owned, amount);

        public static int MaxAffordable(PropertyDef p, EconomyDef e, int owned, double cash) =>
            MaxAffordable(p.BaseCost, e.CostGrowth, owned, cash);

        public static double ManualSellPrice(PropertyDef p, EconomyDef e, int owned) =>
            SellPrice(p.BaseCost, e.CostGrowth, owned, e.ManualSaleShare);

        public static double ForcedSellPrice(PropertyDef p, EconomyDef e, int owned) =>
            SellPrice(p.BaseCost, e.CostGrowth, owned, e.ForcedSaleShare);

        /// <summary>Price of a tier upgrade: CostMultiplier x BaseCost (04 §2).</summary>
        public static double TierCost(PropertyDef p, TierDef tier) => tier.CostMultiplier * p.BaseCost;

        /// <summary>
        /// Price of an automation step: PriceScale x CostMultiplier x BaseCost of the group's most expensive type (04 §3, D-045).
        /// </summary>
        public static double AutomationCost(BalanceData balance, int groupIndex, int stepIndex)
        {
            var types = balance.PropertiesInGroup(groupIndex);
            if (types.Count == 0) throw new ArgumentOutOfRangeException(nameof(groupIndex));
            var top = 0.0;
            foreach (var i in types) top = Math.Max(top, balance.Properties[i].BaseCost);
            return balance.Economy.AutomationPriceScale * balance.Automation[stepIndex].CostMultiplier * top;
        }
    }
}
