using Landlord.Core.Commands;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;

namespace Landlord.UI
{
    /// <summary>
    /// What the UI may see and do (08 §2.1 rule 2): read state, send commands. Implemented by GameRoot.
    /// Views never write to <see cref="State"/> directly.
    /// </summary>
    public interface IGameSession
    {
        BalanceData Balance { get; }
        /// <summary>Read-only for views.</summary>
        GameState State { get; }
        /// <summary>Run time with sub-step precision.</summary>
        double Now { get; }

        KnockResult Knock();
        BuyResult BuyProperty(int type, BuyAmount amount);
        TierError BuyTier(int type);
        KnockUpgradeError BuyKnockUpgrade();
        GroupUpgradeError BuyAutomation(int group);
        GroupUpgradeError HireTaxStaff(int group);
    }
}
