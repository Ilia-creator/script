using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HarborBay.EditorTools
{
    /// <summary>
    /// One-click project setup: creates the Main scene, adds it to Build Settings and applies
    /// mobile player settings (landscape, IL2CPP, ARM64, bundle id). Runs automatically the first time
    /// the project is opened, and is available any time from the menu: Harbor Bay > Set Up Project.
    /// </summary>
    [InitializeOnLoad]
    public static class HarborBaySetup
    {
        const string ScenePath = "Assets/HarborBay/Scenes/Main.unity";
        const string BundleId = "com.yourstudio.harborbay";

        static HarborBaySetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!System.IO.File.Exists(ScenePath)) SetUp();
            };
        }

        [MenuItem("Harbor Bay/Set Up Project")]
        public static void SetUp()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            // Scene: just a camera and a light; GameBootstrap builds the rest at runtime.
            if (!System.IO.File.Exists(ScenePath))
            {
                System.IO.Directory.CreateDirectory("Assets/HarborBay/Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            EditorSceneManager.OpenScene(ScenePath);

            // Player settings
            PlayerSettings.companyName = "Your Studio";
            PlayerSettings.productName = "Harbor Bay";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, BundleId);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
            PlayerSettings.iOS.targetOSVersionString = "13.0";
            PlayerSettings.gpuSkinning = true;

            // The touch controls use the classic Input Manager. Switch "Input System (New) only" to "Both".
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings != null && settings.Length > 0)
            {
                var so = new SerializedObject(settings[0]);
                var prop = so.FindProperty("activeInputHandler");
                if (prop != null && prop.intValue == 1)
                {
                    prop.intValue = 2;
                    so.ApplyModifiedProperties();
                    Debug.LogWarning("Harbor Bay: Active Input Handling set to 'Both'. Restart the Unity editor for it to take effect.");
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log("Harbor Bay: project set up. Press Play to start in Neon Downtown.");
        }
    }
}
