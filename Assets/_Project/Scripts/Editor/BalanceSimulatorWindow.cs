using System.Collections.Generic;
using System.IO;
using System.Linq;
using Landlord.Core.Config;
using Landlord.Core.Formatting;
using Landlord.Core.Sim;
using UnityEditor;
using UnityEngine;

namespace Landlord.EditorTools
{
    /// <summary>
    /// Landlord ▸ Balance ▸ Simulator: runs the C# bot (S1-12) on the tuned balance and shows milestones.
    /// CSVs go to Logs/sim_cs/ (git-ignored), same layout as Tools/BalanceSim/out/.
    /// </summary>
    public sealed class BalanceSimulatorWindow : EditorWindow
    {
        private static readonly string[] ScenarioNames = { "ACTIVE", "B", "C" };

        private int _scenario;
        private float _hours = 3;
        private bool _coreParity = true;
        private SimReport _report;
        private Vector2 _scroll;
        private double _elapsedMs;

        [MenuItem("Landlord/Balance/Simulator")]
        public static void Open() => GetWindow<BalanceSimulatorWindow>("Balance Simulator");

        private void OnGUI()
        {
            EditorGUILayout.LabelField("C# balance simulator (tuned preset)", EditorStyles.boldLabel);
            _scenario = EditorGUILayout.Popup("Scenario", _scenario, ScenarioNames);
            _hours = EditorGUILayout.FloatField("Game hours", Mathf.Max(0.1f, _hours));
            _coreParity = EditorGUILayout.Toggle(new GUIContent("Core parity mode",
                "Maintenance off, like Tools/BalanceSim/parity.py, until expenses (S2-1) exist in C#"), _coreParity);

            if (GUILayout.Button("Run", GUILayout.Height(28))) Run();

            if (_report == null) return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"{_report.Scenario.Name}: {NumberFormatter.FormatDuration(_report.Seconds)} game time, " +
                                       $"{NumberFormatter.FormatDuration(_report.OnlineSeconds)} online, ran in {_elapsedMs:0} ms");
            if (GUILayout.Button("Save CSV to Logs/sim_cs")) Save();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var kv in _report.Milestones.OrderBy(kv => kv.Key.StartsWith("earned_") ? 1 : 0).ThenBy(kv => kv.Value))
            {
                var value = kv.Key.StartsWith("earned_")
                    ? "$" + NumberFormatter.Format(kv.Value)
                    : NumberFormatter.FormatDuration(kv.Value);
                EditorGUILayout.LabelField(kv.Key, value);
            }
            EditorGUILayout.EndScrollView();
        }

        private void Run()
        {
            var balance = BalancePresets.Tuned();
            if (_coreParity) balance.Economy.MaintenanceRate = 0;
            var scenario = SimScenario.All()[_scenario];
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _report = SimRunner.Run(balance, scenario, _hours * 3600.0);
            _elapsedMs = watch.Elapsed.TotalMilliseconds;
        }

        private void Save()
        {
            var dir = Path.GetFullPath(Path.Combine("Logs", "sim_cs"));
            Directory.CreateDirectory(dir);
            var name = _report.Scenario.Name.ToLowerInvariant();
            File.WriteAllText(Path.Combine(dir, name + "_milestones.csv"), _report.MilestonesCsv());
            File.WriteAllText(Path.Combine(dir, name + "_timeline.csv"), _report.TimelineCsv());
            EditorUtility.RevealInFinder(dir);
        }
    }
}
