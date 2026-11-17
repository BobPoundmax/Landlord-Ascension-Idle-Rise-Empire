using System.Collections.Generic;

namespace Landlord.Core.Sim
{
    /// <summary>Daily online window: starts at <see cref="StartHour"/>, lasts <see cref="Seconds"/>.</summary>
    public readonly struct SimSession
    {
        public SimSession(double startHour, double seconds)
        {
            StartHour = startHour;
            Seconds = seconds;
        }

        public double StartHour { get; }
        public double Seconds { get; }
    }

    /// <summary>Player behaviour profile, mirroring SCENARIOS in Tools/BalanceSim/sim.py.</summary>
    public sealed class SimScenario
    {
        public string Name { get; set; }
        public string Description { get; set; }
        /// <summary>Null = always online.</summary>
        public List<SimSession> Sessions { get; set; }
        public double Days { get; set; } = 1;
        public double KnockRate { get; set; } = 2;
        /// <summary>How much the bot values hand upgrades (share of online time it really knocks).</summary>
        public double KnockWeight { get; set; } = 1;

        public static SimScenario Active() => new SimScenario
        {
            Name = "ACTIVE",
            Description = "Online non-stop, 2 knocks/s (targets of 02 §8)",
            Days = 1,
            KnockRate = 2,
            KnockWeight = 1,
        };

        public static SimScenario Balanced() => new SimScenario
        {
            Name = "B",
            Description = "5 sessions/day x 5 min (8, 12, 16, 20, 23 h), 2 knocks/s",
            Sessions = new List<SimSession> { new SimSession(8, 300), new SimSession(12, 300), new SimSession(16, 300), new SimSession(20, 300), new SimSession(23, 300) },
            Days = 30,
            KnockRate = 2,
            KnockWeight = 0.3,
        };

        public static SimScenario Relaxed() => new SimScenario
        {
            Name = "C",
            Description = "2 sessions/day x 15 min (9, 21 h), 1.5 knocks/s",
            Sessions = new List<SimSession> { new SimSession(9, 900), new SimSession(21, 900) },
            Days = 30,
            KnockRate = 1.5,
            KnockWeight = 0.3,
        };

        public static IReadOnlyList<SimScenario> All() => new[] { Active(), Balanced(), Relaxed() };

        /// <summary>Is the player online at <paramref name="t"/>; if not, seconds until the next session.</summary>
        public bool IsOnline(double t, out double secondsToNext)
        {
            secondsToNext = 0;
            if (Sessions == null || Sessions.Count == 0) return true;

            var timeOfDay = t % 86400;
            var next = double.MaxValue;
            foreach (var s in Sessions)
            {
                var start = s.StartHour * 3600;
                if (timeOfDay >= start && timeOfDay < start + s.Seconds) return true;
                var wait = ((start - timeOfDay) % 86400 + 86400) % 86400;
                if (wait < next) next = wait;
            }
            secondsToNext = next;
            return false;
        }
    }
}
