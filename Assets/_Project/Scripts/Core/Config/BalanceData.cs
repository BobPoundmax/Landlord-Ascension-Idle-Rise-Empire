using System.Collections.Generic;

namespace Landlord.Core.Config
{
    /// <summary>
    /// All balance numbers as plain C# (08 §2.1). Filled from BalanceConfig (ScriptableObject), CSV import
    /// or <see cref="BalancePresets"/>; later overridden by Remote Config. Systems read only from here.
    /// </summary>
    public sealed class BalanceData
    {
        public List<GroupDef> Groups { get; set; } = new List<GroupDef>();
        public List<PropertyDef> Properties { get; set; } = new List<PropertyDef>();
        public List<TierDef> Tiers { get; set; } = new List<TierDef>();
        public List<AutomationStepDef> Automation { get; set; } = new List<AutomationStepDef>();
        public List<TaxStaffDef> TaxStaff { get; set; } = new List<TaxStaffDef>();
        public EconomyDef Economy { get; set; } = new EconomyDef();
        public DebtDef Debt { get; set; } = new DebtDef();
        public KnockDef Knock { get; set; } = new KnockDef();
        public WalletDef Wallet { get; set; } = new WalletDef();
        public PrestigeDef Prestige { get; set; } = new PrestigeDef();

        public int PropertyCount => Properties.Count;
        public int GroupCount => Groups.Count;

        public int IndexOfProperty(string id)
        {
            for (var i = 0; i < Properties.Count; i++)
                if (Properties[i].Id == id) return i;
            return -1;
        }

        /// <summary>Indices of the property types in a group, in progression order.</summary>
        public List<int> PropertiesInGroup(int groupIndex)
        {
            var result = new List<int>();
            for (var i = 0; i < Properties.Count; i++)
                if (Properties[i].GroupIndex == groupIndex) result.Add(i);
            return result;
        }

        /// <summary>Returns human-readable problems; empty list means the data is usable.</summary>
        public List<string> Validate() => BalanceValidator.Validate(this);
    }
}
