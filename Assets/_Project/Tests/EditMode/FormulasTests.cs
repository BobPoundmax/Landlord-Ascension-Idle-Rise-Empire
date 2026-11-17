using Landlord.Core.Config;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class FormulasTests
    {
        private const double Growth = 1.15;

        // Reference values computed with Python (Tools/BalanceSim formulas).
        [TestCase(0, 15.0)]
        [TestCase(10, 60.6833660356186)]
        [TestCase(100, 17614701.76050419)]
        public void Cost_MatchesPython(int owned, double expected)
        {
            Assert.AreEqual(expected, Formulas.Cost(15, Growth, owned), expected * 1e-12);
        }

        [Test]
        public void CostOfBatch_MatchesPython()
        {
            Assert.AreEqual(1232.0979657238179, Formulas.Cost(15, Growth, 10, 10), 1e-9);
        }

        [Test]
        public void CostOfBatch_EqualsSumOfSingles()
        {
            var sum = 0.0;
            for (var n = 7; n < 7 + 25; n++) sum += Formulas.Cost(100, Growth, n);
            Assert.AreEqual(sum, Formulas.Cost(100, Growth, 7, 25), sum * 1e-12);
        }

        [Test]
        public void CostOfZeroUnits_IsZero()
        {
            Assert.AreEqual(0, Formulas.Cost(15, Growth, 3, 0));
        }

        [Test]
        public void MaxAffordable_MatchesPython()
        {
            Assert.AreEqual(55, Formulas.MaxAffordable(15, Growth, 10, 1e6));
        }

        [TestCase(0)]
        [TestCase(-5)]
        [TestCase(14.99)]
        public void MaxAffordable_NotEnoughCash_IsZero(double cash)
        {
            Assert.AreEqual(0, Formulas.MaxAffordable(15, Growth, 0, cash));
        }

        [Test]
        public void MaxAffordable_IsExactBoundary()
        {
            for (var owned = 0; owned < 200; owned += 13)
            {
                foreach (var cash in new[] { 15.0, 1e3, 12345.678, 1e9, 1e30, 1e300 })
                {
                    var k = Formulas.MaxAffordable(15, Growth, owned, cash);
                    Assert.LessOrEqual(Formulas.Cost(15, Growth, owned, k), cash, $"owned {owned}, cash {cash}");
                    Assert.Greater(Formulas.Cost(15, Growth, owned, k + 1), cash, $"owned {owned}, cash {cash}");
                }
            }
        }

        [Test]
        public void MaxAffordable_ExactlyEnoughForTwo()
        {
            var cash = Formulas.Cost(100, Growth, 4, 2);
            Assert.AreEqual(2, Formulas.MaxAffordable(100, Growth, 4, cash));
        }

        [Test]
        public void SellPrice_ManualIs75AndForcedIs50PercentOfLastUnit()
        {
            var d = BalancePresets.Tuned();
            var garage = d.Properties[d.IndexOfProperty("garage")];
            var last = Formulas.Cost(garage, d.Economy, 4);

            Assert.AreEqual(0.75 * last, Formulas.ManualSellPrice(garage, d.Economy, 5), 1e-9);
            Assert.AreEqual(0.50 * last, Formulas.ForcedSellPrice(garage, d.Economy, 5), 1e-9);
            Assert.AreEqual(0, Formulas.ManualSellPrice(garage, d.Economy, 0));
        }

        [Test]
        public void TierCost_IsMultiplierTimesBaseCost()
        {
            var d = BalancePresets.Tuned();
            Assert.AreEqual(10 * 15, Formulas.TierCost(d.Properties[0], d.Tiers[0]));
            Assert.AreEqual(5e4 * 100, Formulas.TierCost(d.Properties[1], d.Tiers[3]));
        }

        // Docs/04_Properties.md §3 table: Slums bouncer 13.8K, collector 138K, manager 1.38B; Bedroom bouncer 17.5M.
        [TestCase(0, 0, 13.75e3)]
        [TestCase(0, 1, 137.5e3)]
        [TestCase(0, 3, 1.375e9)]
        [TestCase(1, 0, 17.5e6)]
        public void AutomationCost_IsQuarterOfTierOfTopTypeInGroup(int group, int step, double expected)
        {
            Assert.AreEqual(expected, Formulas.AutomationCost(BalancePresets.Tuned(), group, step), expected * 1e-12);
        }
    }
}
