namespace Landlord.Core.State
{
    /// <summary>Runtime state of one property type in the current run (02 §2.1).</summary>
    public sealed class PropertyState
    {
        public int Count { get; set; }
        /// <summary>Number of tier upgrades bought, in order (04 §2). TierMult = 2^TiersBought.</summary>
        public int TiersBought { get; set; }
        /// <summary>Uncollected rent in money, before tax (D-024: storage holds a sum, not ticks).</summary>
        public double Storage { get; set; }
        /// <summary>Ticks waiting in storage, 0..MaxTicks; at MaxTicks the type idles.</summary>
        public int Ticks { get; set; }
        /// <summary>Seconds accumulated toward the next rent tick.</summary>
        public double TickProgress { get; set; }

        /// <summary>
        /// Automation ladder carry, 0..1: accumulates the step's share per tick; each whole unit sends a tick to Cash.
        /// </summary>
        public double AutomationCarry { get; set; }

        /// <summary>Highest Count ever reached this run (unlock and Silhouette rules, analytics).</summary>
        public int PeakCount { get; set; }

        public bool IsOwned => Count > 0;

        public PropertyState Clone() => (PropertyState)MemberwiseClone();
    }

    /// <summary>Runtime state of a property group: automation ladder and tax staff (04 §3).</summary>
    public sealed class GroupState
    {
        /// <summary>0 = none, 1 = bouncer, 2 = collector, 3 = agent, 4 = manager (index into BalanceData.Automation + 1).</summary>
        public int AutomationStage { get; set; }
        /// <summary>Tax staff slots hired, in order (0..4).</summary>
        public int StaffHired { get; set; }

        public GroupState Clone() => (GroupState)MemberwiseClone();
    }
}
