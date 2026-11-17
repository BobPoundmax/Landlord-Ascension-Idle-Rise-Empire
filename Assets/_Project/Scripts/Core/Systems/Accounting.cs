using System;
using System.Globalization;
using System.Text;
using Landlord.Core.Config;
using Landlord.Core.State;

namespace Landlord.Core.Systems
{
    /// <summary>Live "Books" breakdown for the accounting panel (02 §7).</summary>
    public sealed class AccountingSnapshot
    {
        public double GrossPerSec;
        /// <summary>Share of gross that automation sends to Cash (before tax).</summary>
        public double AutoGrossPerSec;
        public double Stored;
        public int FullStorages;
        public double TaxMin = 1;
        public double TaxMax;
        public string TaxCutsLine = "";
        public double MaintenancePerSec;
        public double InterestPerSec;
        public double AfterTaxPerSec;
        public double NetPerSec;
    }

    /// <summary>Builds the transparency numbers the Books panel shows (02 §7).</summary>
    public static class Accounting
    {
        public static AccountingSnapshot Snapshot(BalanceData balance, GameState state)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (state == null) throw new ArgumentNullException(nameof(state));

            var run = state.Run;
            var snap = new AccountingSnapshot
            {
                GrossPerSec = IncomeSystem.GrossTotal(balance, state),
                Stored = StorageSystem.TotalStored(run),
                MaintenancePerSec = ExpenseSystem.MaintenancePerSecond(balance, run),
            };

            var afterTax = 0.0;
            var autoGross = 0.0;
            var taxMin = 1.0;
            var taxMax = 0.0;
            var anyOwned = false;
            var staff = 0.0;
            var ads = 0.0;
            var tree = 0.0;

            for (var i = 0; i < balance.PropertyCount; i++)
            {
                if (run.Properties[i].Count <= 0 && run.Properties[i].PeakCount <= 0) continue;
                anyOwned = true;
                var gross = IncomeSystem.GrossOfType(balance, state, i);
                var share = StorageSystem.AutomationShare(balance, run, i);
                autoGross += gross * share;
                var tax = TaxSystem.TaxRateOfType(balance, state, i);
                afterTax += gross * (1 - tax);
                if (tax < taxMin) taxMin = tax;
                if (tax > taxMax) taxMax = tax;
                if (StorageSystem.IsIdle(balance, run, i)) snap.FullStorages++;
            }

            for (var g = 0; g < balance.GroupCount; g++)
            {
                var t = TaxSystem.Breakdown(balance, state, g);
                if (t.StaffCut > staff) staff = t.StaffCut;
                if (t.AdCut > ads) ads = t.AdCut;
                if (t.TreeCut > tree) tree = t.TreeCut;
            }

            if (!anyOwned) { taxMin = 0; taxMax = 0; }

            snap.AutoGrossPerSec = autoGross;
            snap.AfterTaxPerSec = afterTax;
            snap.TaxMin = taxMin;
            snap.TaxMax = taxMax;
            snap.TaxCutsLine = FormatCuts(staff, ads, tree);

            if (run.Debt > 0)
            {
                var rate = DebtSystem.RatePerMinute(balance, state);
                snap.InterestPerSec = run.Debt * rate / 60.0;
            }

            snap.NetPerSec = afterTax - snap.MaintenancePerSec - snap.InterestPerSec;
            return snap;
        }

        private static string FormatCuts(double staff, double ads, double tree)
        {
            var sb = new StringBuilder();
            if (tree > 0) Append(sb, "tree −" + P(tree));
            if (ads > 0) Append(sb, "ads −" + P(ads));
            if (staff > 0) Append(sb, "staff −" + P(staff));
            return sb.Length == 0 ? "no cuts yet" : sb.ToString();
        }

        private static void Append(StringBuilder sb, string part)
        {
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(part);
        }

        private static string P(double rate) =>
            (rate * 100).ToString("0", CultureInfo.InvariantCulture) + "%";
    }
}
