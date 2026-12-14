using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CogniVision.Tests.EditMode
{
    /// <summary>User instruction (2026-12-14): the app must work fully offline -- no Unity
    /// Analytics, Insights/Engine Diagnostics, Cloud Diagnostics crash reporting, Ads,
    /// Purchasing, Performance Reporting, or a linked cloud project id, any of which could
    /// send data off the clinic machine. These are Project Settings YAML fields, not code --
    /// Unity itself can silently flip some of them back on (e.g. re-linking a cloud project
    /// in the Editor, or a package update re-enabling Insights), so this is a plain text scan
    /// of the actual committed settings files, run every EditMode suite, not a one-time
    /// manual check. See DECISIONS.md "Step 13b/20: telemetry disabled" for the full list and
    /// why each one was turned off.</summary>
    public class TelemetryDisabledTests
    {
        private static string RepoRoot =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

        private static string ProjectSettingsDir =>
            Path.Combine(RepoRoot, "unity", "CogniVision", "ProjectSettings");

        private static string[] Lines(string fileName) =>
            File.ReadAllText(Path.Combine(ProjectSettingsDir, fileName)).Replace("\r\n", "\n").Split('\n');

        private static void AssertLineEquals(string[] lines, string fileName, string key, string expected)
        {
            string trimmedExpected = $"{key}: {expected}".TrimEnd();
            string match = lines.FirstOrDefault(l => l.Trim().StartsWith(key + ":"));
            Assert.That(match, Is.Not.Null, $"{fileName}: expected a '{key}:' line, found none.");
            Assert.That(match.Trim(), Is.EqualTo(trimmedExpected),
                $"{fileName}: '{key}' must stay '{expected}' to keep the app fully offline -- found '{match.Trim()}'.");
        }

        [Test]
        public void UnityConnectSettings_EveryCloudServiceIsDisabled()
        {
            string[] lines = Lines("UnityConnectSettings.asset");
            AssertLineEquals(lines, "UnityConnectSettings.asset", "m_Enabled", "0");
            AssertLineEquals(lines, "UnityConnectSettings.asset", "m_EngineDiagnosticsEnabled", "0");
            AssertLineEquals(lines, "UnityConnectSettings.asset", "m_EnableCloudDiagnosticsReporting", "0");
            AssertLineEquals(lines, "UnityConnectSettings.asset", "m_CaptureEditorExceptions", "0");

            // UnityPurchasingSettings, UnityAnalyticsSettings, UnityAdsSettings and
            // PerformanceReportingSettings each have their own "m_Enabled: 0" line; the plain
            // key match above only finds the first one (InsightsSettings'). Confirm every
            // "m_Enabled:" line in the whole file is 0 (InsightsSettings' own m_Enabled is
            // also 0) -- none of these five blocks may be switched on.
            foreach (string line in lines.Where(l => l.Trim().StartsWith("m_Enabled:")))
            {
                Assert.That(line.Trim(), Is.EqualTo("m_Enabled: 0"),
                    $"UnityConnectSettings.asset: every service's 'm_Enabled' must stay 0 -- found '{line.Trim()}'.");
            }
        }

        [Test]
        public void ProjectSettings_NoCrashApiAndNoLinkedCloudProject()
        {
            string[] lines = Lines("ProjectSettings.asset");
            AssertLineEquals(lines, "ProjectSettings.asset", "enableCrashReportAPI", "0");
            AssertLineEquals(lines, "ProjectSettings.asset", "cloudEnabled", "0");
            AssertLineEquals(lines, "ProjectSettings.asset", "submitAnalytics", "0");

            string cloudProjectIdLine = lines.First(l => l.Trim().StartsWith("cloudProjectId:"));
            string organizationIdLine = lines.First(l => l.Trim().StartsWith("organizationId:"));
            Assert.That(cloudProjectIdLine.Trim(), Is.EqualTo("cloudProjectId:"),
                "ProjectSettings.asset: cloudProjectId must stay unlinked (empty) so this project cannot report to any Unity cloud account.");
            Assert.That(organizationIdLine.Trim(), Is.EqualTo("organizationId:"),
                "ProjectSettings.asset: organizationId must stay unlinked (empty) so this project cannot report to any Unity cloud account.");
        }
    }
}
