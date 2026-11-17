namespace Landlord.Core.Config
{
    /// <summary>One property type (04 §1). Index in <see cref="BalanceData.Properties"/> = progression order.</summary>
    public sealed class PropertyDef
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public double BaseCost { get; set; }
        /// <summary>Gross rent per second of one unit before tiers and multipliers.</summary>
        public double BaseRent { get; set; }
        /// <summary>Seconds between rent ticks (04 §1.1). Does not change rent per second.</summary>
        public double TickPeriod { get; set; }
        public int GroupIndex { get; set; }
    }

    /// <summary>Group of three property types (03 §4.2): tax rate, automation ladder and staff are per group.</summary>
    public sealed class GroupDef
    {
        public string Id { get; set; }
        public string Name { get; set; }
    }

    /// <summary>Tier upgrade of a type (04 §2): unlocked at Threshold units, costs CostMultiplier x BaseCost.</summary>
    public sealed class TierDef
    {
        public int Threshold { get; set; }
        public double CostMultiplier { get; set; }
        public double IncomeMultiplier { get; set; } = 2;
    }

    /// <summary>One step of the group automation ladder (04 §3, D-045/D-047).</summary>
    public sealed class AutomationStepDef
    {
        public string Id { get; set; }
        /// <summary>Total buildings in the group needed to unlock the step.</summary>
        public int UnlockBuildings { get; set; }
        /// <summary>Share of every rent tick that goes straight to Cash (0.5 to 1.0).</summary>
        public double Share { get; set; }
        /// <summary>Price = AutomationPriceScale x CostMultiplier x BaseCost of the most expensive type in the group.</summary>
        public double CostMultiplier { get; set; }
    }

    public enum StaffUnlockRule
    {
        /// <summary>The group has any automation step.</summary>
        GroupAutomated,
        /// <summary>Total buildings in the group are at least UnlockValue.</summary>
        GroupBuildings,
        /// <summary>All types of the group are owned.</summary>
        AllTypesOwned,
    }

    /// <summary>Group tax staff slot (04 §3.1).</summary>
    public sealed class TaxStaffDef
    {
        public string Id { get; set; }
        /// <summary>Tax cut in rate points (0.02 = minus 2 pp).</summary>
        public double TaxCut { get; set; }
        /// <summary>Price in seconds of the group's gross income.</summary>
        public double CostSecondsOfGross { get; set; }
        public StaffUnlockRule UnlockRule { get; set; }
        public int UnlockValue { get; set; }
    }

    public enum KnockUpgradeKind
    {
        /// <summary>Multiplies the knock base.</summary>
        BaseMultiplier,
        /// <summary>Adds Value x Gross/s to every knock.</summary>
        GrossPercent,
    }

    /// <summary>Hand upgrade for the door knock (02 §2.2).</summary>
    public sealed class KnockUpgradeDef
    {
        public string Id { get; set; }
        public double Cost { get; set; }
        public KnockUpgradeKind Kind { get; set; }
        public double Value { get; set; }
    }
}
