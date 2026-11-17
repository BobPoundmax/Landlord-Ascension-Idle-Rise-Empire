using System;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;

namespace Landlord.Core.Commands
{
    public enum GroupUpgradeError
    {
        None,
        UnknownGroup,
        AllBought,
        /// <summary>Unlock condition not met yet (buildings in group, automation, all types owned).</summary>
        Locked,
        NotEnoughCash,
    }

    /// <summary>
    /// Automation ladder of a group (04 §3, D-045/D-047): bouncer -> collector -> agent -> manager,
    /// bought in order, each a one-time upgrade without commission, covering every type of the group
    /// (also ones opened later). Price = 1/4 of the x2 tier of the group's most expensive type at that grade.
    /// Buying the manager collects the group's storages at once (nothing is left waiting).
    /// </summary>
    public static class BuyAutomationCommand
    {
        public static AutomationStepDef Next(BalanceData balance, GameState state, int group)
        {
            var stage = state.Run.Groups[group].AutomationStage;
            return stage < balance.Automation.Count ? balance.Automation[stage] : null;
        }

        public static int BuildingsInGroup(BalanceData balance, RunState run, int group)
        {
            var total = 0;
            foreach (var i in balance.PropertiesInGroup(group)) total += run.Properties[i].Count;
            return total;
        }

        public static GroupUpgradeError CanBuy(BalanceData balance, GameState state, int group, out double cost)
        {
            cost = 0;
            if (group < 0 || group >= balance.GroupCount) return GroupUpgradeError.UnknownGroup;
            var next = Next(balance, state, group);
            if (next == null) return GroupUpgradeError.AllBought;
            cost = Formulas.AutomationCost(balance, group, state.Run.Groups[group].AutomationStage);
            if (BuildingsInGroup(balance, state.Run, group) < next.UnlockBuildings) return GroupUpgradeError.Locked;
            return state.Run.Cash >= cost ? GroupUpgradeError.None : GroupUpgradeError.NotEnoughCash;
        }

        public static GroupUpgradeError Execute(BalanceData balance, GameState state, int group)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (state == null) throw new ArgumentNullException(nameof(state));

            var error = CanBuy(balance, state, group, out var cost);
            if (error != GroupUpgradeError.None) return error;

            state.Run.Cash -= cost;
            var g = state.Run.Groups[group];
            g.AutomationStage++;

            if (StorageSystem.AutomationShareOfStage(balance, g.AutomationStage) >= 1)
                foreach (var i in balance.PropertiesInGroup(group))
                    CollectAll(balance, state, i);

            return GroupUpgradeError.None;
        }

        /// <summary>Empties a storage into Cash with the group's tax (manager arrival, Prosecutor card).</summary>
        public static double CollectAll(BalanceData balance, GameState state, int type, double multiplier = 1)
        {
            var p = state.Run.Properties[type];
            if (!(p.Storage > 0)) return 0;
            var net = p.Storage * multiplier * (1 - TaxSystem.TaxRateOfType(balance, state, type));
            p.Storage = 0;
            p.Ticks = 0;
            Treasury.Receive(state, net);
            return net;
        }
    }

    /// <summary>
    /// Group tax staff (04 §3.1): 4 slots per group hired in order, each cuts the group's tax
    /// (-2, -3, -4, -6 pp). Price = N seconds of the group's gross; unlock rules per slot.
    /// Staff resets on donation like automation.
    /// </summary>
    public static class HireTaxStaffCommand
    {
        public static TaxStaffDef Next(BalanceData balance, GameState state, int group)
        {
            var hired = state.Run.Groups[group].StaffHired;
            return hired < balance.TaxStaff.Count ? balance.TaxStaff[hired] : null;
        }

        public static bool IsUnlocked(BalanceData balance, GameState state, int group, TaxStaffDef slot)
        {
            var run = state.Run;
            switch (slot.UnlockRule)
            {
                case StaffUnlockRule.GroupAutomated:
                    return run.Groups[group].AutomationStage > 0;
                case StaffUnlockRule.GroupBuildings:
                    return BuyAutomationCommand.BuildingsInGroup(balance, run, group) >= slot.UnlockValue;
                case StaffUnlockRule.AllTypesOwned:
                    foreach (var i in balance.PropertiesInGroup(group))
                        if (run.Properties[i].Count <= 0) return false;
                    return true;
                default:
                    return false;
            }
        }

        public static double Cost(BalanceData balance, GameState state, int group, TaxStaffDef slot) =>
            slot.CostSecondsOfGross * IncomeSystem.GrossOfGroup(balance, state, group);

        public static GroupUpgradeError CanHire(BalanceData balance, GameState state, int group, out double cost)
        {
            cost = 0;
            if (group < 0 || group >= balance.GroupCount) return GroupUpgradeError.UnknownGroup;
            var next = Next(balance, state, group);
            if (next == null) return GroupUpgradeError.AllBought;
            cost = Cost(balance, state, group, next);
            if (!IsUnlocked(balance, state, group, next) || !(cost > 0)) return GroupUpgradeError.Locked;
            return state.Run.Cash >= cost ? GroupUpgradeError.None : GroupUpgradeError.NotEnoughCash;
        }

        public static GroupUpgradeError Execute(BalanceData balance, GameState state, int group)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (state == null) throw new ArgumentNullException(nameof(state));

            var error = CanHire(balance, state, group, out var cost);
            if (error != GroupUpgradeError.None) return error;

            state.Run.Cash -= cost;
            state.Run.Groups[group].StaffHired++;
            return GroupUpgradeError.None;
        }
    }
}
