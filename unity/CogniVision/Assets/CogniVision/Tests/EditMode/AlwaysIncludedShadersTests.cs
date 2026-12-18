using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CogniVision.Tests.EditMode
{
    /// <summary>BLOCKING BUG found 2026-12-18 (user's own HUMAN_CHECKS report on the real
    /// built player, this time): after START SESSION, the real .exe showed only a blank
    /// navy screen, no starfield/Moon/cockpit/fixation/targets, and never went full screen.
    /// Player.log's own stack trace was exact: ArgumentNullException ("Parameter name:
    /// shader") inside Material..ctor, from CockpitInterior.Build's
    /// Shader.Find("CogniVision/SolidUnlit") returning null -- this build-only failure (the
    /// Editor never shows it; Shader.Find always finds any project shader there) is why
    /// nothing in the EditMode/PlayMode suite ever caught it before a real build was tried.
    ///
    /// This is a project-SETTINGS bug (Unity's build-time shader stripping had no static
    /// reference to either custom shader anywhere, since every use is a runtime
    /// Shader.Find(string) call, so it never knew to keep them), not a runtime-logic bug --
    /// the correct, deterministic regression guard is checking the actual setting that
    /// controls stripping (Project Settings > Graphics > Always Included Shaders), the same
    /// level ReleaseBuildCleanlinessTests.cs already checks other build-configuration
    /// properties at, rather than trying to simulate a build. A PlayMode test driving the
    /// real Main scene (already proven, e.g. DemoBackupScenesHealthCheck.cs,
    /// SystemCheckRealInteractionTests.cs) cannot catch this specific bug at all: Shader.Find
    /// always succeeds inside the Editor's own test runner regardless of this setting, so
    /// only an actual Player build strips anything -- and nothing can click through a real
    /// built .exe's UI from outside it without violating CLAUDE.md's no-GUI-automation rule,
    /// since a headless (-batchmode -nographics) run of the real .exe has no way to receive
    /// simulated input at all. This test is the real, targeted guard for the actual root
    /// cause; AlwaysIncludedShadersSetup.EnsureAlwaysIncludedShaders applies the fix itself,
    /// automatically, at the start of every WindowsBuildScript.BuildWindows64 run.</summary>
    public class AlwaysIncludedShadersTests
    {
        private static readonly string[] RequiredShaderNames =
        {
            "CogniVision/SolidUnlit",
            "CogniVision/FixedUnlit",
        };

        [Test]
        public void BothCustomShaders_AreInProjectSettingsAlwaysIncludedShaders()
        {
            var graphicsSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").First();
            var serialized = new SerializedObject(graphicsSettings);
            var alwaysIncluded = serialized.FindProperty("m_AlwaysIncludedShaders");

            var includedShaders = Enumerable.Range(0, alwaysIncluded.arraySize)
                .Select(i => alwaysIncluded.GetArrayElementAtIndex(i).objectReferenceValue as Shader)
                .Where(s => s != null)
                .ToList();

            foreach (string shaderName in RequiredShaderNames)
            {
                var shader = Shader.Find(shaderName);
                Assert.That(shader, Is.Not.Null, $"expected the shader '{shaderName}' to exist in the project at all.");
                Assert.That(includedShaders, Does.Contain(shader),
                    $"'{shaderName}' must be in Project Settings > Graphics > Always Included Shaders, or a real Player build strips it (Shader.Find returns null at runtime there, even though it always succeeds in the Editor) -- every CockpitInterior/BackgroundDressing/DestinationBodyMoon/FixationTarget/TargetAsteroidPlaceholder/StarfieldController/SceneryDirector material would then fail to construct, exactly like the 2026-12-18 blocking bug.");
            }
        }

        [Test]
        public void EnsureAlwaysIncludedShaders_IsIdempotent_NeverDuplicatesEntries()
        {
            CogniVision.Editor.AlwaysIncludedShadersSetup.EnsureAlwaysIncludedShaders();
            CogniVision.Editor.AlwaysIncludedShadersSetup.EnsureAlwaysIncludedShaders();

            var graphicsSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").First();
            var serialized = new SerializedObject(graphicsSettings);
            var alwaysIncluded = serialized.FindProperty("m_AlwaysIncludedShaders");

            foreach (string shaderName in RequiredShaderNames)
            {
                var shader = Shader.Find(shaderName);
                int count = Enumerable.Range(0, alwaysIncluded.arraySize)
                    .Select(i => alwaysIncluded.GetArrayElementAtIndex(i).objectReferenceValue)
                    .Count(s => s == shader);
                Assert.That(count, Is.EqualTo(1), $"'{shaderName}' must appear exactly once in Always Included Shaders, even after running the setup step twice.");
            }
        }
    }
}
