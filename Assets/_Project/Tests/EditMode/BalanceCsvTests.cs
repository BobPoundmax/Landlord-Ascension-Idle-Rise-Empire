using System.Collections.Generic;
using System.IO;
using Landlord.Core.Config;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class BalanceCsvTests
    {
        private static Dictionary<string, string> TunedSheets() => BalanceCsv.Export(BalancePresets.Tuned());

        [Test]
        public void Export_HasAllSheets()
        {
            CollectionAssert.AreEquivalent(BalanceCsv.SheetNames, TunedSheets().Keys);
        }

        [Test]
        public void RoundTrip_IsLossless()
        {
            var sheets = TunedSheets();
            var errors = new List<string>();
            var imported = BalanceCsv.Import(sheets, errors);

            Assert.IsEmpty(errors, string.Join("\n", errors));
            Assert.IsEmpty(imported.Validate());
            var again = BalanceCsv.Export(imported);
            foreach (var name in BalanceCsv.SheetNames)
                Assert.AreEqual(sheets[name], again[name], name);
        }

        [Test]
        public void Import_ReadsTypedValues()
        {
            var errors = new List<string>();
            var d = BalanceCsv.Import(TunedSheets(), errors);

            Assert.AreEqual(18, d.PropertyCount);
            Assert.AreEqual("garage", d.Properties[1].Id);
            Assert.AreEqual(1.0, d.Properties[1].BaseRent, 1e-12);
            Assert.AreEqual(5, d.Properties[17].GroupIndex);
            Assert.AreEqual(StaffUnlockRule.AllTypesOwned, d.TaxStaff[2].UnlockRule);
            Assert.AreEqual(KnockUpgradeKind.GrossPercent, d.Knock.Upgrades[3].Kind);
            Assert.AreEqual(WalletContent.Billionaire, d.Wallet.Outcomes[5].Content);
            Assert.AreEqual(100, d.Economy.MaxTicks);
            Assert.AreEqual(5e6, d.Prestige.ReputationDivisor);
            Assert.AreEqual(777, d.Wallet.BillionaireKnockMultiplier);
        }

        [Test]
        public void Economy_KeysAreReadableNames()
        {
            var economy = TunedSheets()[BalanceCsv.Economy];
            StringAssert.Contains("Economy.CostGrowth,1.15\n", economy);
            StringAssert.Contains("Knock.FatigueMax,30\n", economy);
            StringAssert.Contains("Debt.RateMinPerMinute,0.002\n", economy);
        }

        [Test]
        public void Import_MissingEconomyKey_KeepsDefault()
        {
            var sheets = TunedSheets();
            sheets[BalanceCsv.Economy] = "key,value\nEconomy.MaxTicks,150\n";
            var errors = new List<string>();
            var d = BalanceCsv.Import(sheets, errors);
            Assert.IsEmpty(errors);
            Assert.AreEqual(150, d.Economy.MaxTicks);
            Assert.AreEqual(1.15, d.Economy.CostGrowth);
        }

        [Test]
        public void Import_ReportsProblems()
        {
            var sheets = TunedSheets();
            sheets.Remove(BalanceCsv.Wallet);
            sheets[BalanceCsv.Economy] = "key,value\nEconomy.Nope,1\nKnock.Base,abc\n";
            sheets[BalanceCsv.Properties] = "id,name,base_cost,base_rent,tick_period,group\nbox,Box,15,0.1,10,slums\nbad,Bad,1e3\ncastle,Castle,1e9,1,10,moon\n";

            var errors = new List<string>();
            BalanceCsv.Import(sheets, errors);

            Assert.That(errors, Has.Some.Contains("Missing sheet 'Wallet'"));
            Assert.That(errors, Has.Some.Contains("unknown key 'Economy.Nope'"));
            Assert.That(errors, Has.Some.Contains("'abc' is not a number"));
            Assert.That(errors, Has.Some.Contains("expected 6 columns"));
            Assert.That(errors, Has.Some.Contains("unknown group 'moon'"));
        }

        [Test]
        public void Import_IgnoresBlankLinesCommentsAndCrLf()
        {
            var sheets = TunedSheets();
            sheets[BalanceCsv.Groups] = "id,name\r\n# comment\r\nslums,Slums\r\n\r\nbedroom,Bedroom\r\ncommerce,Commerce\r\nmetropolis,Metropolis\r\npower,Power\r\nspace,Space\r\n";
            var errors = new List<string>();
            var d = BalanceCsv.Import(sheets, errors);
            Assert.IsEmpty(errors, string.Join("\n", errors));
            Assert.AreEqual(6, d.GroupCount);
        }

        [Test]
        public void SplitCsv_HandlesQuotes()
        {
            CollectionAssert.AreEqual(new[] { "a", "b, c", "say \"hi\"", "" }, BalanceCsv.SplitCsv("a,\"b, c\",\"say \"\"hi\"\"\","));
        }

        [Test]
        public void CommittedCsv_MatchesTunedPreset()
        {
            // The CSVs in Assets are the game's balance; the preset is what the parity simulator uses.
            // If you change the balance on purpose, update both (or regenerate parity) - this test keeps them in sync.
            var folder = Path.GetFullPath(Path.Combine("Assets", "_Project", "Config", "Csv"));
            var tuned = TunedSheets();
            foreach (var name in BalanceCsv.SheetNames)
            {
                var file = Path.Combine(folder, name + ".csv");
                Assert.IsTrue(File.Exists(file), "Missing " + file + " (Landlord ▸ Balance ▸ Export Tuned Preset to CSV)");
                Assert.AreEqual(tuned[name], File.ReadAllText(file).Replace("\r\n", "\n"), name + ".csv differs from BalancePresets.Tuned()");
            }
        }
    }
}
