namespace Landlord.Core
{
    /// <summary>
    /// What a run of <see cref="Simulation.Advance"/> did, summed: the "while you were away" report (06 §5)
    /// and simulator statistics. Passed in optionally; systems add to it as they work.
    /// </summary>
    public sealed class SimTotals
    {
        public double Seconds;
        /// <summary>Rent the automation ladder carried to Cash, before tax.</summary>
        public double AutoCollectedGross;
        public double AutoCollectedTax;
        public double Maintenance;
        public double Interest;
        /// <summary>Rent of automated types that did not fit into a full storage.</summary>
        public double LostToFullStorage;

        public double AutoCollectedNet => AutoCollectedGross - AutoCollectedTax;
    }
}
