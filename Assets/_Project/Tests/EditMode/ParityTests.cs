using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Landlord.Core.Config;
using Landlord.Core.Sim;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    /// <summary>
    /// C# simulator vs Python reference (01 Sprint 1: difference > 5% = a bug in one of them).
    /// Reference: Tools/BalanceSim/parity/core_active.csv, produced by `python parity.py` with only the systems
    /// that already exist in Landlord.Core. Regenerate it whenever a system joins both sides.
    /// </summary>
    public class ParityTests
    {
        private const double RelativeTolerance = 0.05;
        private const double AbsoluteToleranceSeconds = 2; // first purchases happen within seconds
        private const double Hours = 3;

        private static Dictionary<string, double> LoadReference()
        {
            var path = Path.GetFullPath(Path.Combine("Tools", "BalanceSim", "parity", "core_active.csv"));
            Assert.IsTrue(File.Exists(path), "Missing reference, run: python Tools/BalanceSim/parity.py\n" + path);
            var result = new Dictionary<string, double>();
            foreach (var line in File.ReadAllLines(path))
            {
                if (line.StartsWith("milestone") || string.IsNullOrWhiteSpace(line)) continue;
                var parts = line.Split(',');
                result[parts[0]] = double.Parse(parts[1], CultureInfo.InvariantCulture);
            }
            return result;
        }

        private static SimReport RunCore()
        {
            var balance = BalancePresets.Tuned();
            balance.Economy.MaintenanceRate = 0; // parity.py CORE: maintenance is not in C# yet (S2-1)
            return SimRunner.Run(balance, SimScenario.Active(), Hours * 3600);
        }

        [Test]
        public void ActiveCore_MatchesPythonWithinFivePercent()
        {
            var reference = LoadReference();
            var report = RunCore();

            var table = new StringBuilder("milestone        python        c#        diff\n");
            var failures = new List<string>();
            foreach (var kv in reference)
            {
                var key = kv.Key;
                var py = kv.Value;
                if (!report.TryGet(key, out var cs))
                {
                    failures.Add($"{key}: missing in C# (python {py:G6})");
                    continue;
                }

                var diff = Math.Abs(cs - py);
                var rel = py != 0 ? diff / Math.Abs(py) : diff;
                var isTime = !key.StartsWith("earned_");
                var ok = rel <= RelativeTolerance || isTime && diff <= AbsoluteToleranceSeconds;
                table.AppendLine($"{key,-14} {py,12:G6} {cs,12:G6} {rel,8:P1}{(ok ? "" : "  <-- FAIL")}");
                if (!ok) failures.Add($"{key}: python {py:G6}, c# {cs:G6} ({rel:P1})");
            }

            TestContext.WriteLine(table.ToString());
            Assert.IsEmpty(failures, string.Join("\n", failures) + "\n\n" + table);
        }

        [Test]
        public void Active_ReachesType7InThreeHours()
        {
            var report = RunCore();
            Assert.IsTrue(report.TryGet("type_7", out _), "the bot should open the Hostel within 3 h of active play");
        }

        [Test]
        public void Runner_IsDeterministic()
        {
            var a = RunCore();
            var b = RunCore();
            Assert.AreEqual(a.MilestonesCsv(), b.MilestonesCsv());
        }

        [Test]
        public void SessionScenario_SkipsOfflineTimeInChunks()
        {
            var balance = BalancePresets.Tuned();
            var report = SimRunner.Run(balance, SimScenario.Balanced(), 86400);
            Assert.AreEqual(5 * 300, report.OnlineSeconds, 1e-9);
            Assert.AreEqual(86400, report.Seconds, 60);
            Assert.AreEqual(144, report.Timeline.Count);
        }

        [Test]
        public void KnockCycleMultiplier_MatchesPython()
        {
            // python: sim.knock_cycle_mult(2.0) with tuned P
            var m = BalanceBot.KnockCycleMultiplier(BalancePresets.Tuned().Knock, 2.0);
            Assert.AreEqual(2.8888888888888888, m, 1e-9);
        }

        [Test]
        public void ScenarioSessions_OnlineWindows()
        {
            var b = SimScenario.Balanced();
            Assert.IsTrue(b.IsOnline(8 * 3600 + 10, out _));
            Assert.IsFalse(b.IsOnline(8 * 3600 + 300, out var wait));
            Assert.AreEqual(4 * 3600 - 300, wait, 1e-9);
            Assert.IsFalse(b.IsOnline(23 * 3600 + 400, out wait));
            Assert.AreEqual(86400 - (23 * 3600 + 400) + 8 * 3600, wait, 1e-9);
        }
    }
}
