using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Landlord.Core.Config
{
    /// <summary>
    /// Balance as a set of CSV sheets (one file per Google Sheet tab, S0-5 / S1-3):
    ///   Groups, Properties, Tiers, Automation, TaxStaff, KnockUpgrades, Wallet  - tables, one row per item;
    ///   Economy - "key,value" rows for every scalar: Economy.*, Debt.*, Knock.*, Wallet.*, Prestige.*.
    /// Pure C#: the Unity importer, tests and tools all use the same parser. Numbers are culture-invariant.
    /// </summary>
    public static class BalanceCsv
    {
        public const string Groups = "Groups";
        public const string Properties = "Properties";
        public const string Tiers = "Tiers";
        public const string Automation = "Automation";
        public const string TaxStaff = "TaxStaff";
        public const string KnockUpgrades = "KnockUpgrades";
        public const string Wallet = "Wallet";
        public const string Economy = "Economy";

        public static readonly string[] SheetNames = { Groups, Properties, Tiers, Automation, TaxStaff, KnockUpgrades, Wallet, Economy };

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------------ export

        /// <summary>Sheet name -> CSV text (LF line ends, header row first).</summary>
        public static Dictionary<string, string> Export(BalanceData d)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            var sheets = new Dictionary<string, string>();

            var sb = new StringBuilder("id,name\n");
            foreach (var g in d.Groups) Row(sb, g.Id, g.Name);
            sheets[Groups] = sb.ToString();

            sb = new StringBuilder("id,name,base_cost,base_rent,tick_period,group\n");
            foreach (var p in d.Properties) Row(sb, p.Id, p.Name, N(p.BaseCost), N(p.BaseRent), N(p.TickPeriod), d.Groups[p.GroupIndex].Id);
            sheets[Properties] = sb.ToString();

            sb = new StringBuilder("threshold,cost_mult,income_mult\n");
            foreach (var t in d.Tiers) Row(sb, t.Threshold.ToString(Inv), N(t.CostMultiplier), N(t.IncomeMultiplier));
            sheets[Tiers] = sb.ToString();

            sb = new StringBuilder("id,unlock_buildings,share,cost_mult\n");
            foreach (var a in d.Automation) Row(sb, a.Id, a.UnlockBuildings.ToString(Inv), N(a.Share), N(a.CostMultiplier));
            sheets[Automation] = sb.ToString();

            sb = new StringBuilder("id,tax_cut,cost_seconds_of_gross,unlock_rule,unlock_value\n");
            foreach (var s in d.TaxStaff) Row(sb, s.Id, N(s.TaxCut), N(s.CostSecondsOfGross), s.UnlockRule.ToString(), s.UnlockValue.ToString(Inv));
            sheets[TaxStaff] = sb.ToString();

            sb = new StringBuilder("id,cost,kind,value\n");
            foreach (var u in d.Knock.Upgrades) Row(sb, u.Id, N(u.Cost), u.Kind.ToString(), N(u.Value));
            sheets[KnockUpgrades] = sb.ToString();

            sb = new StringBuilder("content,weight\n");
            foreach (var o in d.Wallet.Outcomes) Row(sb, o.Content.ToString(), N(o.Weight));
            sheets[Wallet] = sb.ToString();

            sb = new StringBuilder("key,value\n");
            foreach (var (prefix, target) in Scalars(d))
                foreach (var prop in ScalarProperties(target.GetType()))
                    Row(sb, prefix + "." + prop.Name, prop.GetValue(target) is double v ? N(v) : Convert.ToString(prop.GetValue(target), Inv));
            sheets[Economy] = sb.ToString();

            return sheets;
        }

        // ------------------------------------------------------------------ import

        /// <summary>
        /// Builds BalanceData from sheets. Starts from defaults (missing Economy keys keep their default),
        /// so a sheet may omit a scalar; unknown keys and malformed cells are reported in <paramref name="errors"/>.
        /// </summary>
        public static BalanceData Import(IReadOnlyDictionary<string, string> sheets, List<string> errors)
        {
            if (sheets == null) throw new ArgumentNullException(nameof(sheets));
            if (errors == null) throw new ArgumentNullException(nameof(errors));
            var d = new BalanceData();

            foreach (var row in Rows(sheets, Groups, 2, errors))
                d.Groups.Add(new GroupDef { Id = row[0], Name = row[1] });

            foreach (var row in Rows(sheets, Properties, 6, errors))
            {
                var group = d.Groups.FindIndex(g => g.Id == row[5]);
                if (group < 0) errors.Add($"{Properties}: '{row[0]}' has unknown group '{row[5]}'");
                d.Properties.Add(new PropertyDef
                {
                    Id = row[0], Name = row[1],
                    BaseCost = D(row[2], Properties, errors), BaseRent = D(row[3], Properties, errors),
                    TickPeriod = D(row[4], Properties, errors), GroupIndex = group,
                });
            }

            foreach (var row in Rows(sheets, Tiers, 3, errors))
                d.Tiers.Add(new TierDef { Threshold = I(row[0], Tiers, errors), CostMultiplier = D(row[1], Tiers, errors), IncomeMultiplier = D(row[2], Tiers, errors) });

            foreach (var row in Rows(sheets, Automation, 4, errors))
                d.Automation.Add(new AutomationStepDef { Id = row[0], UnlockBuildings = I(row[1], Automation, errors), Share = D(row[2], Automation, errors), CostMultiplier = D(row[3], Automation, errors) });

            foreach (var row in Rows(sheets, TaxStaff, 5, errors))
                d.TaxStaff.Add(new TaxStaffDef
                {
                    Id = row[0], TaxCut = D(row[1], TaxStaff, errors), CostSecondsOfGross = D(row[2], TaxStaff, errors),
                    UnlockRule = E<StaffUnlockRule>(row[3], TaxStaff, errors), UnlockValue = I(row[4], TaxStaff, errors),
                });

            foreach (var row in Rows(sheets, KnockUpgrades, 4, errors))
                d.Knock.Upgrades.Add(new KnockUpgradeDef { Id = row[0], Cost = D(row[1], KnockUpgrades, errors), Kind = E<KnockUpgradeKind>(row[2], KnockUpgrades, errors), Value = D(row[3], KnockUpgrades, errors) });

            foreach (var row in Rows(sheets, Wallet, 2, errors))
                d.Wallet.Outcomes.Add(new WalletOutcomeDef { Content = E<WalletContent>(row[0], Wallet, errors), Weight = D(row[1], Wallet, errors) });

            var targets = new Dictionary<string, object>();
            foreach (var (prefix, target) in Scalars(d)) targets[prefix] = target;
            foreach (var row in Rows(sheets, Economy, 2, errors))
            {
                var dot = row[0].IndexOf('.');
                PropertyInfo prop = null;
                if (dot > 0 && targets.TryGetValue(row[0].Substring(0, dot), out var target))
                    prop = target.GetType().GetProperty(row[0].Substring(dot + 1));
                if (prop == null || !IsScalar(prop))
                {
                    errors.Add($"{Economy}: unknown key '{row[0]}'");
                    continue;
                }
                var owner = targets[row[0].Substring(0, dot)];
                if (prop.PropertyType == typeof(int)) prop.SetValue(owner, I(row[1], Economy, errors));
                else prop.SetValue(owner, D(row[1], Economy, errors));
            }

            return d;
        }

        // ------------------------------------------------------------------ helpers

        private static IEnumerable<(string, object)> Scalars(BalanceData d)
        {
            yield return ("Economy", d.Economy);
            yield return ("Debt", d.Debt);
            yield return ("Knock", d.Knock);
            yield return ("Wallet", d.Wallet);
            yield return ("Prestige", d.Prestige);
        }

        private static IEnumerable<PropertyInfo> ScalarProperties(Type type)
        {
            foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                if (IsScalar(p)) yield return p;
        }

        private static bool IsScalar(PropertyInfo p) =>
            p.CanRead && p.CanWrite && (p.PropertyType == typeof(double) || p.PropertyType == typeof(int));

        private static IEnumerable<string[]> Rows(IReadOnlyDictionary<string, string> sheets, string sheet, int columns, List<string> errors)
        {
            if (!sheets.TryGetValue(sheet, out var text) || text == null)
            {
                errors.Add($"Missing sheet '{sheet}'");
                yield break;
            }

            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var i = 1; i < lines.Length; i++) // line 0 is the header
            {
                var line = lines[i];
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                var cells = SplitCsv(line);
                if (cells.Count < columns)
                {
                    errors.Add($"{sheet} line {i + 1}: expected {columns} columns, got {cells.Count}");
                    continue;
                }
                yield return cells.ToArray();
            }
        }

        /// <summary>Minimal RFC 4180 split: commas, double-quoted cells with "" escapes.</summary>
        public static List<string> SplitCsv(string line)
        {
            var cells = new List<string>();
            var cell = new StringBuilder();
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else cell.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { cells.Add(cell.ToString().Trim()); cell.Clear(); }
                else cell.Append(c);
            }
            cells.Add(cell.ToString().Trim());
            return cells;
        }

        private static void Row(StringBuilder sb, params string[] cells)
        {
            for (var i = 0; i < cells.Length; i++)
            {
                if (i > 0) sb.Append(',');
                var c = cells[i] ?? "";
                sb.Append(c.IndexOfAny(new[] { ',', '"' }) >= 0 ? "\"" + c.Replace("\"", "\"\"") + "\"" : c);
            }
            sb.Append('\n');
        }

        /// <summary>Shortest text that parses back to the same double (G15 when it round-trips, else G17).</summary>
        public static string N(double v)
        {
            var s = v.ToString("G15", Inv);
            return double.Parse(s, NumberStyles.Float, Inv) == v ? s : v.ToString("G17", Inv);
        }

        private static double D(string s, string sheet, List<string> errors)
        {
            if (double.TryParse(s, NumberStyles.Float, Inv, out var v)) return v;
            errors.Add($"{sheet}: '{s}' is not a number");
            return 0;
        }

        private static int I(string s, string sheet, List<string> errors)
        {
            if (int.TryParse(s, NumberStyles.Integer, Inv, out var v)) return v;
            errors.Add($"{sheet}: '{s}' is not an integer");
            return 0;
        }

        private static T E<T>(string s, string sheet, List<string> errors) where T : struct
        {
            if (Enum.TryParse<T>(s, true, out var v)) return v;
            errors.Add($"{sheet}: '{s}' is not a {typeof(T).Name}");
            return default;
        }
    }
}
