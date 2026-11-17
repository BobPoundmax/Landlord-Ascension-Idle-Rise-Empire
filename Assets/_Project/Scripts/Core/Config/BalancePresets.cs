using System;
using System.Collections.Generic;

namespace Landlord.Core.Config
{
    /// <summary>
    /// Built-in balance presets, mirroring Tools/BalanceSim/balance_config.py.
    /// Used by tests and the C# simulator until the CSV importer (S1-3) provides BalanceConfig assets.
    /// Keep in sync with the Python config: the two simulators must agree within 5% (01 Sprint 1).
    /// </summary>
    public static class BalancePresets
    {
        /// <summary>Accepted balance (D-038): base payback = 100 s x 1.8^(i-1) from the Garage on.</summary>
        public static BalanceData Tuned()
        {
            var d = Docs();
            d.Prestige.ReputationDivisor = 5e6;
            d.Prestige.StatusDivisor = 1e10;
            RescaleRentsByPayback(d.Properties, firstPayback: 100, growth: 1.8);
            return d;
        }

        /// <summary>Numbers exactly as written in Docs v0.7 (preset "docs" in Python).</summary>
        public static BalanceData Docs()
        {
            var d = new BalanceData();

            AddGroup(d, "slums", "Slums");
            AddGroup(d, "bedroom", "Bedroom");
            AddGroup(d, "commerce", "Commerce");
            AddGroup(d, "metropolis", "Metropolis");
            AddGroup(d, "power", "Power");
            AddGroup(d, "space", "Space");

            AddProperty(d, "box", "Cardboard Box", 15, 0.1, 10, 0);
            AddProperty(d, "garage", "Garage", 100, 1, 30, 0);
            AddProperty(d, "room", "Shared Room", 1.1e3, 8, 15, 0);
            AddProperty(d, "micro", "Micro-studio", 12e3, 47, 40, 1);
            AddProperty(d, "flat", "Panel Flat", 130e3, 260, 20, 1);
            AddProperty(d, "townhouse", "Townhouse", 1.4e6, 1.4e3, 60, 1);
            AddProperty(d, "hostel", "Hostel", 20e6, 7.8e3, 12, 2);
            AddProperty(d, "office", "Office Center", 330e6, 44e3, 90, 2);
            AddProperty(d, "mall", "Shopping Mall", 5.1e9, 260e3, 25, 2);
            AddProperty(d, "block", "Residential Block", 75e9, 1.6e6, 45, 3);
            AddProperty(d, "tower", "Skyscraper", 1e12, 10e6, 120, 3);
            AddProperty(d, "resort", "Resort Island", 14e12, 65e6, 30, 3);
            AddProperty(d, "city", "Private City", 170e12, 430e6, 75, 4);
            AddProperty(d, "country", "Country", 2.1e15, 2.9e9, 18, 4);
            AddProperty(d, "continent", "Continent", 26e15, 21e9, 100, 4);
            AddProperty(d, "planet", "Planet", 310e15, 150e9, 35, 5);
            AddProperty(d, "starsystem", "Star System", 71e18, 1.1e12, 80, 5);
            AddProperty(d, "galaxy", "Galaxy", 12e21, 8.3e12, 60, 5);

            int[] tierThresholds = { 1, 10, 25, 50, 100, 250, 500, 1000 };
            double[] tierCosts = { 10, 50, 500, 5e4, 5e6, 5e8, 5e11, 5e14 };
            for (var i = 0; i < tierThresholds.Length; i++)
                d.Tiers.Add(new TierDef { Threshold = tierThresholds[i], CostMultiplier = tierCosts[i], IncomeMultiplier = 2 });

            d.Automation.Add(new AutomationStepDef { Id = "bouncer", UnlockBuildings = 10, Share = 0.50, CostMultiplier = 50 });
            d.Automation.Add(new AutomationStepDef { Id = "collector", UnlockBuildings = 25, Share = 0.75, CostMultiplier = 500 });
            d.Automation.Add(new AutomationStepDef { Id = "agent", UnlockBuildings = 50, Share = 0.90, CostMultiplier = 5e4 });
            d.Automation.Add(new AutomationStepDef { Id = "manager", UnlockBuildings = 100, Share = 1.0, CostMultiplier = 5e6 });

            d.TaxStaff.Add(new TaxStaffDef { Id = "student_accountant", TaxCut = 0.02, CostSecondsOfGross = 600, UnlockRule = StaffUnlockRule.GroupAutomated });
            d.TaxStaff.Add(new TaxStaffDef { Id = "tax_consultant", TaxCut = 0.03, CostSecondsOfGross = 3600, UnlockRule = StaffUnlockRule.GroupBuildings, UnlockValue = 50 });
            d.TaxStaff.Add(new TaxStaffDef { Id = "optimization_lawyer", TaxCut = 0.04, CostSecondsOfGross = 6 * 3600, UnlockRule = StaffUnlockRule.AllTypesOwned });
            d.TaxStaff.Add(new TaxStaffDef { Id = "inside_man", TaxCut = 0.06, CostSecondsOfGross = 24 * 3600, UnlockRule = StaffUnlockRule.GroupBuildings, UnlockValue = 250 });

            AddKnockUpgrade(d, "knuckles", 100, KnockUpgradeKind.BaseMultiplier, 2);
            AddKnockUpgrade(d, "fingerless_glove", 500, KnockUpgradeKind.BaseMultiplier, 2);
            AddKnockUpgrade(d, "signet_rings", 25e3, KnockUpgradeKind.BaseMultiplier, 2);
            AddKnockUpgrade(d, "hammer", 50e3, KnockUpgradeKind.GrossPercent, 0.01);
            AddKnockUpgrade(d, "lion_knocker", 5e6, KnockUpgradeKind.GrossPercent, 0.01);
            AddKnockUpgrade(d, "golden_lion", 500e6, KnockUpgradeKind.GrossPercent, 0.01);
            AddKnockUpgrade(d, "battering_ram", 50e9, KnockUpgradeKind.GrossPercent, 0.01);
            AddKnockUpgrade(d, "collector_squad", 5e12, KnockUpgradeKind.GrossPercent, 0.01);
            AddKnockUpgrade(d, "orbital_knock", 500e15, KnockUpgradeKind.GrossPercent, 0.01);
            AddKnockUpgrade(d, "knock_through_space", 50e21, KnockUpgradeKind.GrossPercent, 0.01);

            AddWallet(d, WalletContent.Cash, 50);
            AddWallet(d, WalletContent.Marketer, 25);
            AddWallet(d, WalletContent.TaxConsultant, 10);
            AddWallet(d, WalletContent.Prosecutor, 8);
            AddWallet(d, WalletContent.Realtor, 5);
            AddWallet(d, WalletContent.Billionaire, 1);
            AddWallet(d, WalletContent.IrsNotice, 1);

            return d;
        }

        /// <summary>Port of balance_config.rents_by_payback: BaseRent = cost / (first x growth^(i-1)), the Box is unchanged.</summary>
        public static void RescaleRentsByPayback(List<PropertyDef> properties, double firstPayback, double growth)
        {
            for (var i = 1; i < properties.Count; i++)
                properties[i].BaseRent = properties[i].BaseCost / (firstPayback * Math.Pow(growth, i - 1));
        }

        private static void AddGroup(BalanceData d, string id, string name) =>
            d.Groups.Add(new GroupDef { Id = id, Name = name });

        private static void AddProperty(BalanceData d, string id, string name, double cost, double rent, double period, int group) =>
            d.Properties.Add(new PropertyDef { Id = id, Name = name, BaseCost = cost, BaseRent = rent, TickPeriod = period, GroupIndex = group });

        private static void AddKnockUpgrade(BalanceData d, string id, double cost, KnockUpgradeKind kind, double value) =>
            d.Knock.Upgrades.Add(new KnockUpgradeDef { Id = id, Cost = cost, Kind = kind, Value = value });

        private static void AddWallet(BalanceData d, WalletContent content, double weight) =>
            d.Wallet.Outcomes.Add(new WalletOutcomeDef { Content = content, Weight = weight });
    }
}
