using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CogniVision.Session.UI;

namespace CogniVision.Editor
{
    /// <summary>SPEC.md section 13.1: the real app's entry point. `ClinicianAppController`
    /// (Step 13b) builds its entire screen flow from StreamingAssets at runtime and needs
    /// nothing else in the scene -- but no scene anywhere in the project actually referenced
    /// it before this (every existing .unity file is a Step 7/8/9/12 dev/preview scene).
    /// Found while preparing the Windows build for Milestone A's end-to-end test: the real
    /// shell had literally never been instantiated, in a scene or a test, so nothing had ever
    /// proven `ClinicianAppController.Start()` even runs without throwing. One-off setup
    /// tool, run once via `-executeMethod CogniVision.Editor.MainSceneSetup.CreateAndRegisterMainScene`
    /// -- creates Assets/CogniVision/Scenes/Main.unity and makes it the sole build scene,
    /// through Unity's own SceneManager/EditorBuildSettings APIs rather than hand-authored
    /// scene YAML.</summary>
    public static class MainSceneSetup
    {
        private const string ScenePath = "Assets/CogniVision/Scenes/Main.unity";

        [MenuItem("CogniVision/Create Main Scene")]
        public static void CreateAndRegisterMainScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var appObject = new GameObject("ClinicianApp");
            appObject.AddComponent<ClinicianAppController>();

            EditorSceneManager.SaveScene(scene, ScenePath);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            Debug.Log($"MainSceneSetup: created {ScenePath} and set it as the sole build scene."); // allow-literal: Editor-only tooling diagnostic, never ships
        }
    }
}
