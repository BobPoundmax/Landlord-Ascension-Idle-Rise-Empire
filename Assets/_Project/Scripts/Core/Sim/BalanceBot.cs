using System;
using Landlord.Core.Commands;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;

namespace Landlord.Core.Sim
{
    /// <summary>
    /// Greedy bot player, a port of Bot in Tools/BalanceSim/sim.py.
    /// Every online second: knock at KnockRate (rests when the hand is exhausted and storages are empty),
    /// then buy the option with the shortest payback (unit, tier upgrade, hand upgrade) while Cash allows;
    /// if the best option is unaffordable it waits for it rather than buying something worse.
    /// Grows with the core: automation ladder, tax staff, ads, wallet and donation join their systems.
    /// </summary>
    public sealed class BalanceBot
    {
        private const int MaxPurchasesPerSecond = 200;

        private enum Kind { Buy = 0, Knock = 1, Tier = 2 } // order = Python's string order "buy" < "knock" < "tier"

        private readonly BalanceData _balance;
        private readonly SimScenario _scenario;
        private readonly double _knockCycleMultiplier;

        public BalanceBot(BalanceData balance, SimScenario scenario)
        {
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _knockCycleMultiplier = KnockCycleMultiplier(balance.Knock, scenario.KnockRate);
        }

        /// <summary>Called when the bot buys something: (kind, index) -> milestone key, e.g. "type_5", "knock_3".</summary>
        public event Action<string> Milestone;

        /// <summary>One online second starting at run time <paramref name="t"/>.</summary>
        public void Act(GameState state, double t)
        {
            Knock(state, t);
            Buy(state);
        }

        private void Knock(GameState state, double t)
        {
            var rate = _scenario.KnockRate;
            if (!(rate > 0)) return;
            var knocks = (int)Math.Round(rate);
            var interval = 1.0 / rate;
            for (var k = 0; k < knocks; k++)
            {
                var now = t + k * interval;
                var resting = KnockSystem.IsExhausted(state.Run.Knock, now);
                if (resting && KnockSystem.RentTarget(state.Run) < 0) return; // nothing owed: wait out the rest
                KnockSystem.Knock(_balance, state, now);
            }
        }

        private void Buy(GameState state)
        {
            for (var n = 0; n < MaxPurchasesPerSecond; n++)
            {
                if (!BestOption(state, out var kind, out var index, out var cost)) return;
                if (state.Run.Cash < cost) return;

                switch (kind)
                {
                    case Kind.Buy:
                        var first = state.Run.Properties[index].Count == 0;
                        BuyPropertyCommand.Execute(_balance, state, index, BuyAmount.One);
                        if (first) Milestone?.Invoke("type_" + (index + 1));
                        break;
                    case Kind.Tier:
                        BuyTierCommand.Execute(_balance, state, index);
                        break;
                    case Kind.Knock:
                        BuyKnockUpgradeCommand.Execute(_balance, state);
                        Milestone?.Invoke("knock_" + state.Run.Knock.UpgradesBought);
                        break;
                }
            }
        }

        private bool BestOption(GameState state, out Kind kind, out int index, out double cost)
        {
            var bestKind = Kind.Buy;
            var bestIndex = -1;
            var bestCost = 0.0;
            var bestPayback = double.MaxValue;
            var found = false;

            // Same ordering as Python's min() over (payback, cost, kind, index) tuples.
            void Consider(double payback, double c, Kind k, int i)
            {
                if (!(payback > 0) || double.IsInfinity(payback)) return;
                var better = !found
                             || payback < bestPayback
                             || payback == bestPayback && (c < bestCost || c == bestCost && ((int)k < (int)bestKind || k == bestKind && i < bestIndex));
                if (!better) return;
                found = true;
                bestPayback = payback;
                bestCost = c;
                bestKind = k;
                bestIndex = i;
            }

            var run = state.Run;
            var prestige = IncomeSystem.PrestigeMultiplier(_balance, state.Meta);
            var maintRate = _balance.Economy.MaintenanceRate;

            var top = 0;
            for (var i = 0; i < run.Properties.Count; i++)
                if (run.Properties[i].Count > 0) top = i;

            var last = Math.Min(_balance.PropertyCount - 1, top + 1);
            for (var i = 0; i <= last; i++)
            {
                var p = run.Properties[i];
                var unitRent = IncomeSystem.UnitRent(_balance, run, i);
                var netFactor = 1 - TaxSystem.TaxRateOfType(_balance, state, i);

                var unitGain = unitRent * prestige * netFactor - maintRate * unitRent;
                var price = Formulas.Cost(_balance.Properties[i], _balance.Economy, p.Count);
                if (unitGain > 0) Consider(price / unitGain, price, Kind.Buy, i);

                if (p.Count == 0) continue;
                var typeNet = unitRent * p.Count * prestige * netFactor - maintRate * unitRent * p.Count;
                var tier = BuyTierCommand.Next(_balance, state, i);
                if (tier != null && p.Count >= tier.Threshold && typeNet > 0)
                {
                    var c = Formulas.TierCost(_balance.Properties[i], tier);
                    Consider(c / typeNet, c, Kind.Tier, i);
                }
            }

            var upgrade = BuyKnockUpgradeCommand.Next(_balance, state);
            if (upgrade != null)
            {
                var bought = run.Knock.UpgradesBought;
                var gross = IncomeSystem.GrossTotal(_balance, state);
                Parts(bought, out var m0, out var p0);
                Parts(bought + 1, out var m1, out var p1);
                var dv = _balance.Knock.Base * (m1 - m0) + (p1 - p0) * gross;
                var gain = dv * _scenario.KnockRate * _knockCycleMultiplier * _scenario.KnockWeight;
                if (gain > 0) Consider(upgrade.Cost / gain, upgrade.Cost, Kind.Knock, bought);
            }

            kind = bestKind;
            index = bestIndex;
            cost = bestCost;
            return found;
        }

        private void Parts(int bought, out double mult, out double pct)
        {
            mult = 1;
            pct = 0;
            for (var i = 0; i < Math.Min(bought, _balance.Knock.Upgrades.Count); i++)
            {
                var u = _balance.Knock.Upgrades[i];
                if (u.Kind == KnockUpgradeKind.BaseMultiplier) mult *= u.Value;
                else pct += u.Value;
            }
        }

        /// <summary>
        /// Average persistence per online second over a full knock + rest cycle (sim.py knock_cycle_mult):
        /// the bot's estimate of what a hand upgrade is worth.
        /// </summary>
        public static double KnockCycleMultiplier(KnockDef knock, double rate)
        {
            if (!(rate > 0)) return 0;
            var step = 1.0 / rate <= knock.PersistenceIntervalSeconds ? knock.PersistenceStep * rate : 0.0;
            var c = 1.0;
            var total = 0.0;
            var seconds = (int)knock.FatigueMax;
            for (var s = 0; s < seconds; s++)
            {
                var c1 = Math.Min(knock.PersistenceMax, c + step);
                total += 0.5 * (c + c1);
                c = c1;
            }
            return total / (seconds + knock.FatigueRestSeconds);
        }
    }
}
