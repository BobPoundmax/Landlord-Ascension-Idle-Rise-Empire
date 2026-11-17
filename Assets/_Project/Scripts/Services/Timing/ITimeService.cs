using System;

namespace Landlord.Services.Timing
{
    /// <summary>
    /// The only source of wall-clock and frame time for the game (S1-9, 08 §4.2).
    /// Real implementation in play; <see cref="MockTimeService"/> in tests and the debug panel (+8 h, x10 speed).
    /// Game rules never read DateTime.Now or Time.* directly.
    /// </summary>
    public interface ITimeService
    {
        /// <summary>Current UTC time in DateTime ticks (saves and offline time, never local time).</summary>
        long UtcNowTicks { get; }

        /// <summary>Real seconds since the previous frame, unaffected by Time.timeScale.</summary>
        double DeltaTime { get; }
    }

    /// <summary>Settable time for tests and the debug panel. Time only moves when told to.</summary>
    public sealed class MockTimeService : ITimeService
    {
        public MockTimeService(DateTime utcStart)
        {
            UtcNowTicks = utcStart.ToUniversalTime().Ticks;
        }

        public MockTimeService() : this(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)) { }

        public long UtcNowTicks { get; private set; }

        public double DeltaTime { get; set; }

        public DateTime UtcNow => new DateTime(UtcNowTicks, DateTimeKind.Utc);

        /// <summary>Moves wall-clock time; negative values simulate the player turning the clock back.</summary>
        public void Advance(double seconds) => UtcNowTicks += (long)Math.Round(seconds * TimeSpan.TicksPerSecond);

        /// <summary>Sets the next frame's delta and moves the wall clock by the same amount.</summary>
        public void Frame(double deltaSeconds)
        {
            DeltaTime = deltaSeconds;
            Advance(deltaSeconds);
        }
    }

    /// <summary>
    /// Offline duration with clock-tamper guards (08 §4.1, §4.3): a clock set back gives 0,
    /// and the result is capped (TechCap, 7 days by default) to bound the catch-up simulation.
    /// </summary>
    public static class OfflineTime
    {
        public const double DefaultCapSeconds = 7 * 24 * 3600;

        public static double SecondsSince(long lastSaveUtcTicks, long nowUtcTicks, double capSeconds = DefaultCapSeconds)
        {
            if (lastSaveUtcTicks <= 0 || nowUtcTicks <= lastSaveUtcTicks) return 0;
            var seconds = (nowUtcTicks - lastSaveUtcTicks) / (double)TimeSpan.TicksPerSecond;
            return Math.Min(seconds, capSeconds);
        }
    }
}
