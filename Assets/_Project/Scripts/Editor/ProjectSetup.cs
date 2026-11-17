using System.IO;
using Landlord.Bootstrap;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Landlord.EditorTools
{
    /// <summary>
    /// One-click project configuration (Android target, player settings, bootstrap scene).
    /// Idempotent: safe to run again. Batch mode:
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod Landlord.EditorTools.ProjectSetup.Configure
    /// </summary>
    public static class ProjectSetup
    {
        public const string BootstrapScenePath = "Assets/_Project/Scenes/Bootstrap.unity";
        private const string ApplicationId = "com.landlordascension.idle";

        [MenuItem("Landlord/Setup/Configure Project")]
        public static void Configure()
        {
            ConfigurePlayer();
            ImportTextMeshProEssentials();
            CreateBootstrapScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] Done.");
        }

        /// <summary>TMP needs its default font and settings in Assets/TextMesh Pro, otherwise texts render empty.</summary>
        [MenuItem("Landlord/Setup/Import TMP Essentials")]
        public static void ImportTextMeshProEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return;
            var package = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            if (!File.Exists(package))
            {
                Debug.LogError("[ProjectSetup] TMP Essential Resources not found at " + package);
                return;
            }
            // Interactive editor only: in batch mode the import is queued and lost on -quit
            // (the resources are committed to git, so a fresh clone does not need this).
#pragma warning disable CS0618
            AssetDatabase.ImportPackage(package, false);
#pragma warning restore CS0618
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Landlord Ascension";
            PlayerSettings.productName = "Landlord Ascension: Idle Rise Empire";
            PlayerSettings.bundleVersion = "0.0.1";
            PlayerSettings.Android.bundleVersionCode = 1;

            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, ApplicationId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.runInBackground = false;

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }

        private static void CreateBootstrapScene()
        {
            if (!File.Exists(BootstrapScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
                var cam = camera.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 9.6f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.16f, 0.17f, 0.2f);
                camera.transform.position = new Vector3(0, 0, -10);

                new GameObject("GameRoot", typeof(GameRoot));

                EditorSceneManager.SaveScene(scene, BootstrapScenePath);
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootstrapScenePath, true) };
        }
    }
}
