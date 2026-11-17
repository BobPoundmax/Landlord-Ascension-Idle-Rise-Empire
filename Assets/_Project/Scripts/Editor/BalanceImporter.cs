using System.Collections.Generic;
using System.IO;
using Landlord.Bootstrap;
using Landlord.Core.Config;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Landlord.EditorTools
{
    /// <summary>
    /// S1-3: CSV sheets -> BalanceConfig asset -> GameRoot in the Bootstrap scene.
    /// Workflow: export the Google Sheet tabs as CSV into Assets/_Project/Config/Csv (file = tab name),
    /// then Landlord ▸ Balance ▸ Import. Errors are listed in the Console and nothing is wired on failure.
    /// </summary>
    public static class BalanceImporter
    {
        public const string CsvFolder = "Assets/_Project/Config/Csv";
        public const string AssetPath = "Assets/_Project/Config/BalanceConfig.asset";

        [MenuItem("Landlord/Balance/Import CSV")]
        public static void ImportMenu() => Import();

        /// <summary>Creates/refreshes BalanceConfig.asset from the CSV folder. Returns false on errors.</summary>
        public static bool Import()
        {
            AssetDatabase.Refresh();
            var sheets = new List<TextAsset>();
            var missing = new List<string>();
            foreach (var name in BalanceCsv.SheetNames)
            {
                var asset = AssetDatabase.LoadAssetAtPath<TextAsset>($"{CsvFolder}/{name}.csv");
                if (asset == null) missing.Add(name);
                else sheets.Add(asset);
            }
            if (missing.Count > 0)
            {
                Debug.LogError($"[BalanceImporter] Missing sheets in {CsvFolder}: {string.Join(", ", missing)}. " +
                               "Use Landlord ▸ Balance ▸ Export Tuned Preset to CSV to create them.");
                return false;
            }

            var config = AssetDatabase.LoadAssetAtPath<BalanceConfig>(AssetPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<BalanceConfig>();
                AssetDatabase.CreateAsset(config, AssetPath);
            }
            config.SetSheets(sheets);
            EditorUtility.SetDirty(config);

            var errors = new List<string>();
            var data = config.Load(errors);
            if (errors.Count > 0)
            {
                Debug.LogError("[BalanceImporter] Balance has errors:\n" + string.Join("\n", errors));
                AssetDatabase.SaveAssets();
                return false;
            }

            AssetDatabase.SaveAssets();
            WireIntoBootstrapScene(config);
            Debug.Log($"[BalanceImporter] Imported {data.PropertyCount} properties, {data.Tiers.Count} tiers, " +
                      $"{data.Knock.Upgrades.Count} hand upgrades into {AssetPath}.");
            return true;
        }

        /// <summary>Writes the tuned preset (Tools/BalanceSim, D-038) as CSV: the starting point for the Google Sheet.</summary>
        [MenuItem("Landlord/Balance/Export Tuned Preset to CSV")]
        public static void ExportTuned()
        {
            Directory.CreateDirectory(CsvFolder);
            foreach (var kv in BalanceCsv.Export(BalancePresets.Tuned()))
                File.WriteAllText(Path.Combine(CsvFolder, kv.Key + ".csv"), kv.Value);
            AssetDatabase.Refresh();
            Debug.Log("[BalanceImporter] Exported tuned preset to " + CsvFolder);
        }

        /// <summary>Batch mode: export (if missing) + import. -executeMethod Landlord.EditorTools.BalanceImporter.ExportAndImport</summary>
        public static void ExportAndImport()
        {
            if (!File.Exists(Path.Combine(CsvFolder, BalanceCsv.Properties + ".csv"))) ExportTuned();
            if (!Import()) EditorApplication.Exit(1);
        }

        private static void WireIntoBootstrapScene(BalanceConfig config)
        {
            var path = ProjectSetup.BootstrapScenePath;
            var scene = EditorSceneManager.GetSceneByPath(path);
            var openedHere = !scene.IsValid() || !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            foreach (var go in scene.GetRootGameObjects())
            {
                var root = go.GetComponentInChildren<GameRoot>(true);
                if (root == null) continue;
                var so = new SerializedObject(root);
                var prop = so.FindProperty("_balanceConfig");
                if (prop.objectReferenceValue != config)
                {
                    prop.objectReferenceValue = config;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
            }

            if (openedHere && EditorSceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
