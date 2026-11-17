using System.Collections.Generic;

namespace Landlord.Core.Config
{
    /// <summary>Sanity checks for <see cref="BalanceData"/>. Run after every import and in tests.</summary>
    public static class BalanceValidator
    {
        public static List<string> Validate(BalanceData d)
        {
            var errors = new List<string>();
            if (d == null)
            {
                errors.Add("BalanceData is null");
                return errors;
            }

            if (d.Groups.Count == 0) errors.Add("No groups");
            if (d.Properties.Count == 0) errors.Add("No properties");

            var ids = new HashSet<string>();
            for (var i = 0; i < d.Properties.Count; i++)
            {
                var p = d.Properties[i];
                var tag = $"Property #{i + 1} '{p.Id}'";
                if (string.IsNullOrEmpty(p.Id)) errors.Add($"Property #{i + 1}: empty id");
                else if (!ids.Add(p.Id)) errors.Add($"{tag}: duplicate id");
                if (!(p.BaseCost > 0)) errors.Add($"{tag}: BaseCost must be > 0");
                if (!(p.BaseRent > 0)) errors.Add($"{tag}: BaseRent must be > 0");
                if (!(p.TickPeriod > 0)) errors.Add($"{tag}: TickPeriod must be > 0");
                if (p.GroupIndex < 0 || p.GroupIndex >= d.Groups.Count) errors.Add($"{tag}: GroupIndex {p.GroupIndex} out of range");
                if (i > 0)
                {
                    var prev = d.Properties[i - 1];
                    if (!(p.BaseCost > prev.BaseCost)) errors.Add($"{tag}: BaseCost must grow along progression");
                    if (p.GroupIndex < prev.GroupIndex) errors.Add($"{tag}: groups must follow progression order");
                }
            }

            for (var g = 0; g < d.Groups.Count; g++)
                if (d.PropertiesInGroup(g).Count == 0) errors.Add($"Group '{d.Groups[g].Id}' has no properties");

            for (var i = 0; i < d.Tiers.Count; i++)
            {
                var t = d.Tiers[i];
                if (t.Threshold <= 0) errors.Add($"Tier #{i + 1}: Threshold must be > 0");
                if (!(t.CostMultiplier > 0)) errors.Add($"Tier #{i + 1}: CostMultiplier must be > 0");
                if (!(t.IncomeMultiplier >= 1)) errors.Add($"Tier #{i + 1}: IncomeMultiplier must be >= 1");
                if (i > 0 && t.Threshold <= d.Tiers[i - 1].Threshold) errors.Add($"Tier #{i + 1}: thresholds must grow");
            }

            for (var i = 0; i < d.Automation.Count; i++)
            {
                var s = d.Automation[i];
                if (!(s.Share > 0 && s.Share <= 1)) errors.Add($"Automation step #{i + 1}: Share must be in (0, 1]");
                if (i > 0 && s.Share <= d.Automation[i - 1].Share) errors.Add($"Automation step #{i + 1}: Share must grow");
                if (i > 0 && s.UnlockBuildings <= d.Automation[i - 1].UnlockBuildings) errors.Add($"Automation step #{i + 1}: unlock must grow");
            }

            var e = d.Economy;
            if (!(e.CostGrowth > 1)) errors.Add("Economy.CostGrowth must be > 1");
            if (e.MaxTicks <= 0) errors.Add("Economy.MaxTicks must be > 0");
            if (!(e.TaxFloor >= 0 && e.TaxFloor <= e.TaxStart && e.TaxStart < 1)) errors.Add("Economy: need 0 <= TaxFloor <= TaxStart < 1");
            if (!(e.ForcedSaleShare <= e.ManualSaleShare)) errors.Add("Economy: forced sale must not pay more than manual sale");

            var debt = d.Debt;
            if (!(debt.RateMinPerMinute > 0 && debt.RateMinPerMinute <= debt.RateMaxPerMinute)) errors.Add("Debt: need 0 < RateMin <= RateMax");

            var k = d.Knock;
            if (!(k.PersistenceMax >= 1)) errors.Add("Knock.PersistenceMax must be >= 1");
            if (!(k.PersistenceIntervalSeconds < k.PersistenceResetSeconds)) errors.Add("Knock: streak interval must be shorter than reset pause");
            for (var i = 1; i < k.Upgrades.Count; i++)
                if (!(k.Upgrades[i].Cost > k.Upgrades[i - 1].Cost)) errors.Add($"Knock upgrade #{i + 1}: cost must grow");

            var w = d.Wallet;
            if (w.Outcomes.Count == 0) errors.Add("Wallet: no outcomes");
            foreach (var o in w.Outcomes)
                if (o.Weight < 0) errors.Add($"Wallet outcome {o.Content}: negative weight");
            if (!(w.IntervalMin > 0 && w.IntervalMin <= w.IntervalMax)) errors.Add("Wallet: need 0 < IntervalMin <= IntervalMax");

            var pr = d.Prestige;
            if (!(pr.ReputationDivisor > 0) || !(pr.StatusDivisor > 0)) errors.Add("Prestige divisors must be > 0");

            return errors;
        }
    }
}
