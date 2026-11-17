using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Landlord.Core.Config;
using Landlord.Core.State;
using Landlord.Core.Systems;

namespace Landlord.Core.Sim
{
    /// <summary>One timeline sample (every <see cref="SimRunner.SampleSeconds"/> of game time).</summary>
    public readonly struct SimSample
    {
        public SimSample(double time, double cash, double runEarned, double gross, double stored, int topType)
        {
            Time = time;
            Cash = cash;
            RunEarned = runEarned;
            Gross = gross;
            Stored = stored;
            TopType = topType;
        }

        public double Time { get; }
        public double Cash { get; }
        public double RunEarned { get; }
        public double Gross { get; }
        public double Stored { get; }
        /// <summary>1-based number of the most expensive owned type.</summary>
        public int TopType { get; }
    }

    public sealed class SimReport
    {
        public SimScenario Scenario { get; set; }
        public double Seconds { get; set; }
        public double OnlineSeconds { get; set; }
        /// <summary>First time (seconds since start) of each event: type_N, knock_K, earned_Mm (value = RunEarned).</summary>
        public Dictionary<string, double> Milestones { get; } = new Dictionary<string, double>();
        public List<SimSample> Timeline { get; } = new List<SimSample>();
        public GameState FinalState { get; set; }

        public bool TryGet(string key, out double value) => Milestones.TryGetValue(key, out value);

        public string TimelineCsv()
        {
            var sb = new StringBuilder("time_s,cash,run_earned,gross_per_s,stored,top_type\n");
            foreach (var s in Timeline)
                sb.Append(string.Format(CultureInfo.InvariantCulture, "{0},{1:R},{2:R},{3:R},{4:R},{5}\n",
                    s.Time, s.Cash, s.RunEarned, s.Gross, s.Stored, s.TopType));
            return sb.ToString();
        }

        public string MilestonesCsv()
        {
            var sb = new StringBuilder("milestone,value\n");
            foreach (var kv in Milestones)
                sb.Append(kv.Key).Append(',').Append(kv.Value.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
            return sb.ToString();
        }
    }

    /// <summary>
    /// Runs a scenario through the real core (Simulation.Advance + commands + BalanceBot), like sim.py's simulate():
    /// online seconds step by 1 s with the bot acting, offline time jumps in chunks of up to 60 s.
    /// </summary>
    public static class SimRunner
    {
        public const double SampleSeconds = 600;
        private const double OfflineChunk = 60;

        public static SimReport Run(BalanceData balance, SimScenario scenario, double? seconds = null)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (scenario == null) throw new ArgumentNullException(nameof(scenario));

            var end = seconds ?? scenario.Days * 86400;
            var state = GameStateFactory.NewGame(balance);
            var simulation = new Simulation(balance);
            var bot = new BalanceBot(balance, scenario);
            var report = new SimReport { Scenario = scenario };

            var t = 0.0;
            bot.Milestone += key =>
            {
                if (!report.Milestones.ContainsKey(key)) report.Milestones[key] = t;
            };

            var nextSample = SampleSeconds;
            while (t < end)
            {
                double dt;
                if (scenario.IsOnline(t, out var wait))
                {
                    dt = 1;
                    simulation.Advance(state, dt);
                    bot.Act(state, t);
                    report.OnlineSeconds += dt;
                }
                else
                {
                    dt = Math.Min(OfflineChunk, Math.Max(1, wait));
                    simulation.Advance(state, dt, SimMode.Offline);
                }

                t += dt;
                while (t >= nextSample)
                {
                    report.Milestones["earned_" + (int)(nextSample / 60) + "m"] = state.Run.RunEarned;
                    report.Timeline.Add(Sample(balance, state, nextSample));
                    nextSample += SampleSeconds;
                }
            }

            report.Seconds = t;
            report.FinalState = state;
            return report;
        }

        private static SimSample Sample(BalanceData balance, GameState state, double time)
        {
            var top = 0;
            for (var i = 0; i < state.Run.Properties.Count; i++)
                if (state.Run.Properties[i].Count > 0) top = i + 1;
            return new SimSample(time, state.Run.Cash, state.Run.RunEarned, IncomeSystem.GrossTotal(balance, state),
                StorageSystem.TotalStored(state.Run), top);
        }
    }
}
