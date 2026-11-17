using System;

namespace Landlord.Services.Timing
{
    /// <summary>Real time: system UTC clock and Unity's unscaled frame delta.</summary>
    public sealed class UnityTimeService : ITimeService
    {
        public long UtcNowTicks => DateTime.UtcNow.Ticks;

        public double DeltaTime => UnityEngine.Time.unscaledDeltaTime;
    }
}
