using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CogniVision.Editor
{
    /// <summary>BLOCKING BUG found 2026-12-18 (user's own HUMAN_CHECKS report on the real
    /// built player): after START SESSION, the live session showed only a blank navy
    /// screen -- no starfield, no Moon/cockpit, no fixation cross, no targets -- even though
    /// everything worked in the Editor. Player.log's own stack trace was exact:
    /// ArgumentNullException ("Value cannot be null. Parameter name: shader") inside
    /// Material..ctor, from CockpitInterior.Build's Shader.Find("CogniVision/SolidUnlit")
    /// call returning null.
    ///
    /// Root cause: CogniVision's two custom shaders (CvSolidUnlit.shader "CogniVision/
    /// SolidUnlit", CvFixedUnlit.shader "CogniVision/FixedUnlit") are looked up everywhere
    /// in this project ONLY by Shader.Find(string) at runtime -- CockpitInterior,
    /// BackgroundDressing, DestinationBodyMoon, FixationTarget, TargetAsteroidPlaceholder,
    /// StarfieldController, SceneryDirector. No Material asset or prefab in the project ever
    /// references either shader directly, so Unity's build-time shader stripping had no way
    /// to know they were needed and stripped both out of the Windows build entirely. The
    /// Editor never shows this bug because Shader.Find can always locate any project shader
    /// there, stripped-build or not -- this is Unity's own well-known "works in Editor,
    /// Shader.Find returns null in a build" gotcha.
    ///
    /// Fix: both shaders are added to Project Settings > Graphics > Always Included Shaders,
    /// which guarantees Unity compiles them into every build regardless of what statically
    /// references them. Applied automatically, idempotently, at the start of every
    /// WindowsBuildScript.BuildWindows64 run (not just once by hand in the Editor) so this
    /// can never silently regress if GraphicsSettings.asset is ever regenerated or these
    /// shaders are renamed/replaced.</summary>
    public static class AlwaysIncludedShadersSetup
    {
        private static readonly string[] RequiredShaderNames =
        {
            "CogniVision/SolidUnlit",
            "CogniVision/FixedUnlit",
        };

        [MenuItem("CogniVision/Ensure Always-Included Shaders")]
        public static void EnsureAlwaysIncludedShaders()
        {
            var graphicsSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").First();
            var serialized = new SerializedObject(graphicsSettings);
            var alwaysIncluded = serialized.FindProperty("m_AlwaysIncludedShaders");

            foreach (string shaderName in RequiredShaderNames)
            {
                var shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    Debug.LogError($"AlwaysIncludedShadersSetup: shader '{shaderName}' not found in the project at all -- cannot add it to Always Included Shaders."); // allow-literal: Editor-only tooling diagnostic, never ships
                    continue;
                }

                bool alreadyPresent = Enumerable.Range(0, alwaysIncluded.arraySize)
                    .Select(i => alwaysIncluded.GetArrayElementAtIndex(i).objectReferenceValue)
                    .Any(existing => existing == shader);
                if (alreadyPresent) continue;

                int newIndex = alwaysIncluded.arraySize;
                alwaysIncluded.InsertArrayElementAtIndex(newIndex);
                alwaysIncluded.GetArrayElementAtIndex(newIndex).objectReferenceValue = shader;
                Debug.Log($"AlwaysIncludedShadersSetup: added '{shaderName}' to Always Included Shaders."); // allow-literal: Editor-only tooling diagnostic, never ships
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
