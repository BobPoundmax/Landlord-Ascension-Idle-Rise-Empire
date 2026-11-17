namespace Landlord.Core.State
{
    /// <summary>Door knock state (02 §2.2). Times are run-clock seconds (<see cref="RunState.Clock"/>).</summary>
    public sealed class KnockState
    {
        /// <summary>Hand upgrades bought, in order (0..10).</summary>
        public int UpgradesBought { get; set; }
        /// <summary>Streak multiplier x1..x5 (D-042).</summary>
        public double Persistence { get; set; } = 1;
        /// <summary>Fatigue meter, 0..FatigueMax (D-041).</summary>
        public double Fatigue { get; set; }
        public double LastKnockTime { get; set; } = TimeConstants.Never;
        /// <summary>While Clock is before this, the hand rests: persistence is locked at x1.</summary>
        public double ExhaustedUntil { get; set; } = TimeConstants.Never;

        public KnockState Clone() => (KnockState)MemberwiseClone();
    }

    public static class TimeConstants
    {
        /// <summary>"Never happened" marker for timestamps. Finite, so it serializes to plain JSON.</summary>
        public const double Never = -1e18;
    }
}
