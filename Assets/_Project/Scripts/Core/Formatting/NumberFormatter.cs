using System;
using System.Globalization;

namespace Landlord.Core.Formatting
{
    /// <summary>
    /// Short money format for idle numbers: 999, 1.50K, 23.4M, 1.00Sx ... (S1-10).
    /// Three significant digits from 1 000 on. Suffixes: K M B T Qa Qi Sx Sp Oc No Dc, then
    /// UDc DDc TDc QaDc ... Vg (1e63) ... up to the centillion range; beyond that, scientific "1.23e306".
    /// Culture-invariant: the decimal separator is always a dot (localized formats come with Unity Localization, Alpha).
    /// </summary>
    public static class NumberFormatter
    {
        private static readonly string[] FirstIllions = { "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No", "Dc" };
        private static readonly string[] Units = { "", "U", "D", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No" };
        private static readonly string[] Tens = { "", "Dc", "Vg", "Tg", "Qd", "Qq", "Sg", "St", "Og", "Ng" };
        private static readonly string[] Suffixes = BuildSuffixes();

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>Suffix for 1000^<paramref name="group"/> (group 1 = K). Null when out of the named range.</summary>
        public static string Suffix(int group) => group >= 0 && group < Suffixes.Length ? Suffixes[group] : null;

        public static string Format(double value)
        {
            if (double.IsNaN(value)) return "NaN";
            if (double.IsPositiveInfinity(value)) return "∞";
            if (double.IsNegativeInfinity(value)) return "-∞";
            if (value < 0) return "-" + Format(-value);

            if (value < 1000) return FormatSmall(value);

            var group = (int)Math.Floor(Math.Log10(value) / 3);
            var mantissa = value / Math.Pow(1000, group);

            // Rounding to 3 significant digits can carry over: 999.6K -> 1.00M.
            var rounded = RoundToSignificant(mantissa, 3);
            if (rounded >= 1000)
            {
                group++;
                rounded /= 1000;
            }
            else if (rounded < 1)
            {
                group--;
                rounded *= 1000;
            }

            var suffix = Suffix(group);
            if (suffix == null) return value.ToString("0.00e0", Invariant);
            return Mantissa(rounded) + suffix;
        }

        /// <summary>Per-second rate: "+1.20K/s", "-35.0/s".</summary>
        public static string FormatRate(double perSecond) =>
            (perSecond < 0 ? "" : "+") + Format(perSecond) + "/s";

        /// <summary>Duration for timers: "45s", "3m 05s", "2h 30m", "6d 4h".</summary>
        public static string FormatDuration(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0) seconds = 0;
            var s = (long)Math.Ceiling(seconds - 1e-9);
            if (s < 60) return s + "s";
            if (s < 3600) return (s / 60) + "m " + (s % 60).ToString("00", Invariant) + "s";
            if (s < 86400) return (s / 3600) + "h " + (s % 3600 / 60).ToString("00", Invariant) + "m";
            return (s / 86400) + "d " + (s % 86400 / 3600) + "h";
        }

        private static string FormatSmall(double value)
        {
            if (value == Math.Floor(value)) return value.ToString("0", Invariant);
            if (value < 10) return value.ToString("0.00", Invariant);
            if (value < 100) return value.ToString("0.0", Invariant);
            var whole = Math.Round(value, MidpointRounding.AwayFromZero);
            return whole >= 1000 ? Format(whole) : whole.ToString("0", Invariant);
        }

        private static string Mantissa(double m)
        {
            if (m < 10) return m.ToString("0.00", Invariant);
            if (m < 100) return m.ToString("0.0", Invariant);
            return m.ToString("0", Invariant);
        }

        private static double RoundToSignificant(double m, int digits)
        {
            var decimals = digits - 1 - (int)Math.Floor(Math.Log10(m));
            if (decimals < 0) decimals = 0;
            return Math.Round(m, decimals, MidpointRounding.AwayFromZero);
        }

        private static string[] BuildSuffixes()
        {
            // index = group of thousands: 0 -> "", 1 -> K, 2 -> M (illion #1), ..., 101 -> centillion range end.
            var list = new System.Collections.Generic.List<string> { "", "K" };
            for (var illion = 1; illion < 100; illion++)
            {
                list.Add(illion <= 10
                    ? FirstIllions[illion - 1]
                    : Units[illion % 10] + Tens[illion / 10]);
            }
            return list.ToArray();
        }
    }
}
