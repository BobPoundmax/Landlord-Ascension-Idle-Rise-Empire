using Landlord.Core.Formatting;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class NumberFormatterTests
    {
        [TestCase(0, "0")]
        [TestCase(15, "15")]
        [TestCase(999, "999")]
        [TestCase(0.1, "0.10")]
        [TestCase(17.25, "17.3")]
        [TestCase(123.4, "123")]
        [TestCase(999.6, "1.00K")]
        [TestCase(1000, "1.00K")]
        [TestCase(1500, "1.50K")]
        [TestCase(12345, "12.3K")]
        [TestCase(999499, "999K")]
        [TestCase(999500, "1.00M")]
        [TestCase(1.38e9, "1.38B")]
        [TestCase(1e12, "1.00T")]
        [TestCase(2.1e15, "2.10Qa")]
        [TestCase(26e15, "26.0Qa")]
        [TestCase(71e18, "71.0Qi")]
        [TestCase(1e21, "1.00Sx")]
        [TestCase(5e24, "5.00Sp")]
        [TestCase(1e30, "1.00No")]
        [TestCase(1e33, "1.00Dc")]
        [TestCase(6e36, "6.00UDc")]
        [TestCase(1e63, "1.00Vg")]
        [TestCase(1e66, "1.00UVg")]
        [TestCase(1e93, "1.00Tg")]
        public void Format_KnownValues(double value, string expected)
        {
            Assert.AreEqual(expected, NumberFormatter.Format(value));
        }

        [Test]
        public void Format_Negative()
        {
            Assert.AreEqual("-1.50K", NumberFormatter.Format(-1500));
            Assert.AreEqual("-0.50", NumberFormatter.Format(-0.5));
        }

        [Test]
        public void Format_Specials()
        {
            Assert.AreEqual("∞", NumberFormatter.Format(double.PositiveInfinity));
            Assert.AreEqual("NaN", NumberFormatter.Format(double.NaN));
        }

        [Test]
        public void Format_BeyondNamedRange_IsScientific()
        {
            StringAssert.Contains("e", NumberFormatter.Format(1e305));
            StringAssert.Contains("e", NumberFormatter.Format(double.MaxValue));
        }

        [Test]
        public void Suffixes_AreUniqueAcrossTheNamedRange()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            for (var g = 1; NumberFormatter.Suffix(g) != null; g++)
                Assert.IsTrue(seen.Add(NumberFormatter.Suffix(g)), "duplicate suffix at group " + g);
            Assert.Greater(seen.Count, 90);
        }

        [Test]
        public void Format_EveryPowerOfTenHasThreeSignificantDigits()
        {
            for (var e = 3; e < 300; e++)
            {
                var s = NumberFormatter.Format(System.Math.Pow(10, e));
                var digits = 0;
                foreach (var c in s) if (char.IsDigit(c)) digits++;
                Assert.AreEqual(3, digits, $"1e{e} -> {s}");
            }
        }

        [TestCase(1500, "+1.50K/s")]
        [TestCase(-35, "-35/s")]
        public void FormatRate(double value, string expected)
        {
            Assert.AreEqual(expected, NumberFormatter.FormatRate(value));
        }

        [TestCase(0, "0s")]
        [TestCase(14.2, "15s")]
        [TestCase(185, "3m 05s")]
        [TestCase(9000, "2h 30m")]
        [TestCase(6 * 86400 + 4 * 3600, "6d 4h")]
        public void FormatDuration(double seconds, string expected)
        {
            Assert.AreEqual(expected, NumberFormatter.FormatDuration(seconds));
        }
    }
}
