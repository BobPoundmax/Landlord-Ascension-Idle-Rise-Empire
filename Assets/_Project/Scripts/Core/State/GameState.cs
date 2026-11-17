using System.Collections.Generic;
using Landlord.Core.Events;

namespace Landlord.Core.State
{
    /// <summary>
    /// Whole game state (08 §2.1). Plain C#: no Unity types, no logic beyond helpers.
    /// Changed only by Systems and Commands; UI reads it. Saved via a separate SaveData DTO (S2-7).
    /// </summary>
    public sealed class GameState
    {
        public MetaState Meta { get; set; } = new MetaState();
        public RunState Run { get; set; } = new RunState();
        /// <summary>UTC ticks of the last save; offline time is measured from here (08 §4.2).</summary>
        public long LastSaveUtcTicks { get; set; }
        /// <summary>Last 50 cash ops for the Books panel (02 §7). Session-only, not saved.</summary>
        public OperationLedger Ledger { get; } = new OperationLedger();

        public GameState Clone() => new GameState
        {
            Meta = Meta.Clone(),
            Run = Run.Clone(),
            LastSaveUtcTicks = LastSaveUtcTicks,
        };
    }

    /// <summary>Everything that survives a donation (03 §5).</summary>
    public sealed class MetaState
    {
        /// <summary>Collected after tax over all runs: basis of Reputation (03 §2).</summary>
        public double LifetimeEarned { get; set; }
        /// <summary>Reputation already granted by earlier donations.</summary>
        public long ReputationGranted { get; set; }
        public long ReputationUnspent { get; set; }
        /// <summary>Biggest single donation (RunEarned at donation): basis of Philanthropist Status (03 §3).</summary>
        public double RecordDonation { get; set; }
        public int DonationCount { get; set; }
        /// <summary>Peak gross/s of the previous run: basis of "Inheritance" start cash (03 §4.3).</summary>
        public double PeakGrossLastRun { get; set; }

        /// <summary>Ad tax-relief streak in days (05 §2.1); survives donations. Grown by the ad service (Beta).</summary>
        public int AdStreakDays { get; set; }
        /// <summary>Permanent tax cut from a bought tax bundle S/M/L (05 §3), in rate points.</summary>
        public double TaxBundleCut { get; set; }

        public MetaState Clone() => (MetaState)MemberwiseClone();
    }

    /// <summary>Everything that resets on a donation (03 §5).</summary>
    public sealed class RunState
    {
        /// <summary>Player balance; negative = debt (02 §5.1).</summary>
        public double Cash { get; set; }
        /// <summary>Collected after tax this run (02 §1).</summary>
        public double RunEarned { get; set; }
        /// <summary>Seconds of game time since the run started (online + offline). All run timestamps use it.</summary>
        public double Clock { get; set; }
        public double PeakGross { get; set; }

        /// <summary>Indexed like BalanceData.Properties.</summary>
        public List<PropertyState> Properties { get; set; } = new List<PropertyState>();
        /// <summary>Indexed like BalanceData.Groups.</summary>
        public List<GroupState> Groups { get; set; } = new List<GroupState>();
        public KnockState Knock { get; set; } = new KnockState();

        public double Debt => Cash < 0 ? -Cash : 0;

        public RunState Clone()
        {
            var copy = (RunState)MemberwiseClone();
            copy.Properties = new List<PropertyState>(Properties.Count);
            foreach (var p in Properties) copy.Properties.Add(p.Clone());
            copy.Groups = new List<GroupState>(Groups.Count);
            foreach (var g in Groups) copy.Groups.Add(g.Clone());
            copy.Knock = Knock.Clone();
            return copy;
        }
    }
}
