using Landlord.Core.Config;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class BalanceDataTests
    {
        [Test]
        public void TunedPreset_IsValid()
        {
            var errors = BalancePresets.Tuned().Validate();
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void DocsPreset_IsValid()
        {
            var errors = BalancePresets.Docs().Validate();
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void TunedPreset_HasEighteenTypesInSixGroupsOfThree()
        {
            var d = BalancePresets.Tuned();
            Assert.AreEqual(18, d.PropertyCount);
            Assert.AreEqual(6, d.GroupCount);
            for (var g = 0; g < d.GroupCount; g++)
                Assert.AreEqual(3, d.PropertiesInGroup(g).Count, d.Groups[g].Id);
        }

        // Expected rents: Docs/04_Properties.md §1, column "BaseRent/s (tuned, D-038)".
        [TestCase("box", 0.10)]
        [TestCase("garage", 1.00)]
        [TestCase("room", 6.11)]
        [TestCase("micro", 37.0)]
        [TestCase("flat", 223)]
        [TestCase("townhouse", 1.33e3)]
        [TestCase("hostel", 10.6e3)]
        [TestCase("office", 97.0e3)]
        [TestCase("tower", 50.4e6)]
        [TestCase("galaxy", 9.88e15)]
        public void TunedPreset_RentsMatchDocs(string id, double expected)
        {
            var d = BalancePresets.Tuned();
            var rent = d.Properties[d.IndexOfProperty(id)].BaseRent;
            Assert.AreEqual(expected, rent, expected * 0.006, id);
        }

        [Test]
        public void TunedPreset_TickPeriodsFollowSwingTable()
        {
            double[] expected = { 10, 30, 15, 40, 20, 60, 12, 90, 25, 45, 120, 30, 75, 18, 100, 35, 80, 60 };
            var d = BalancePresets.Tuned();
            for (var i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], d.Properties[i].TickPeriod, d.Properties[i].Id);
        }

        [Test]
        public void TunedPreset_UsesTunedReputationDivisor()
        {
            Assert.AreEqual(5e6, BalancePresets.Tuned().Prestige.ReputationDivisor);
        }

        [Test]
        public void AutomationLadder_SharesAre50_75_90_100()
        {
            var steps = BalancePresets.Tuned().Automation;
            CollectionAssert.AreEqual(new[] { 0.50, 0.75, 0.90, 1.0 }, steps.ConvertAll(s => s.Share));
            CollectionAssert.AreEqual(new[] { 10, 25, 50, 100 }, steps.ConvertAll(s => s.UnlockBuildings));
        }

        [Test]
        public void TaxStaff_CutsSumToFifteenPoints()
        {
            var sum = 0.0;
            foreach (var s in BalancePresets.Tuned().TaxStaff) sum += s.TaxCut;
            Assert.AreEqual(0.15, sum, 1e-12);
        }

        [Test]
        public void Validate_CatchesBrokenData()
        {
            var d = BalancePresets.Tuned();
            d.Properties[3].TickPeriod = 0;
            d.Properties[4].BaseCost = 1;
            d.Properties[5].Id = d.Properties[6].Id;
            d.Economy.TaxFloor = 0.9;

            var errors = d.Validate();

            Assert.That(errors, Has.Some.Contains("TickPeriod"));
            Assert.That(errors, Has.Some.Contains("BaseCost must grow"));
            Assert.That(errors, Has.Some.Contains("duplicate id"));
            Assert.That(errors, Has.Some.Contains("TaxFloor"));
        }

        [Test]
        public void IndexOfProperty_UnknownId_ReturnsMinusOne()
        {
            Assert.AreEqual(-1, BalancePresets.Tuned().IndexOfProperty("castle"));
        }
    }
}
