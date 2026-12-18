using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Session.UI;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 12: System Check. Start is enabled only when every required
    /// check passes (consent/seated/eye-patch/response-key ticked, every non-warning data
    /// check true) -- a warning-only check (e.g. "analysis engine available") never blocks
    /// Start by itself.</summary>
    public class SystemCheckControllerTests
    {
        private static JsonValue DesignTokens() => JsonValue.Parse(@"{
            ""colors"": {
                ""panel-navy"": { ""fill"": ""#0d1530"", ""border"": ""#1e2b52"" },
                ""text-primary-dark"": ""#ffffff"",
                ""text-secondary"": ""#7f8db3"",
                ""accent-blue"": { ""glow"": ""#4fb3ff"", ""solid"": ""#2563eb"" },
                ""band-higher"": ""#33d17a"", ""band-mixed"": ""#f0c419"", ""band-lower"": ""#f0554a"", ""band-none"": ""#b8c0d6""
            }
        }");

        private static StringTable Strings() => StringTable.Parse(@"{
            ""strings_version"": ""1"", ""locale"": ""en"",
            ""strings"": {
                ""clinician.system_check.title"": ""SYSTEM CHECK"",
                ""clinician.system_check.seated"": ""Patient seated"",
                ""clinician.system_check.eye_patch"": ""Eye patched"",
                ""clinician.system_check.response_key_hint"": ""Press SPACE once"",
                ""clinician.system_check.response_key_ok"": ""Response key test passed."",
                ""clinician.system_check.start_session"": ""START SESSION"",
                ""clinician.system_check.back_button"": ""Back"",
                ""clinician.system_check.mode_eye_line"": ""Session: {mode}, eye under test: {eye}"",
                ""clinician.system_check.missing_prefix"": ""Still needed: {items}"",
                ""clinician.system_check.display_ready"": ""Display ready"",
                ""clinician.system_check.analysis_available"": ""Analysis engine available""
            }
        }");

        private SystemCheckController _controller;
        private GameObject _gameObject;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("SystemCheckUnderTest");
            _controller = _gameObject.AddComponent<SystemCheckController>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameObject);
        }

        private void BuildWithChecks(IReadOnlyList<SystemCheckController.CheckItem> checks)
        {
            _controller.Build(Strings(), DesignTokens(), "assessment", "left", "Space", checks);
        }

        [Test]
        public void NotReady_UntilAllInteractiveItemsConfirmed()
        {
            BuildWithChecks(new[] { new SystemCheckController.CheckItem("clinician.system_check.display_ready", true) });
            Assert.That(_controller.IsReadyToStart, Is.False);
        }

        [Test]
        public void NotReady_WhenARequiredDataCheckFails()
        {
            BuildWithChecks(new[] { new SystemCheckController.CheckItem("clinician.system_check.display_ready", false) });
            _controller.SeatedToggle.isOn = true;
            _controller.EyePatchToggle.isOn = true;
            Assert.That(_controller.IsReadyToStart, Is.False);
        }

        [Test]
        public void NotReady_WhenResponseKeyNotYetTested()
        {
            BuildWithChecks(new[] { new SystemCheckController.CheckItem("clinician.system_check.display_ready", true) });
            _controller.SeatedToggle.isOn = true;
            _controller.EyePatchToggle.isOn = true;
            Assert.That(_controller.SeatedConfirmed, Is.True);
            Assert.That(_controller.EyePatchConfirmed, Is.True);
            Assert.That(_controller.ResponseKeyTested, Is.False);
            Assert.That(_controller.IsReadyToStart, Is.False, "response key has not been tested yet, so Start must still be blocked");
        }

        [Test]
        public void Ready_WhenEveryRequiredItemIsSatisfied()
        {
            BuildWithChecks(new[] { new SystemCheckController.CheckItem("clinician.system_check.display_ready", true) });
            _controller.SeatedToggle.isOn = true;
            _controller.EyePatchToggle.isOn = true;
            _controller.DebugMarkResponseKeyTested();
            Assert.That(_controller.IsReadyToStart, Is.True);
        }

        [Test]
        public void WarningOnlyCheck_NeverBlocksStart_EvenWhenFalse()
        {
            BuildWithChecks(new[] {
                new SystemCheckController.CheckItem("clinician.system_check.display_ready", true),
                new SystemCheckController.CheckItem("clinician.system_check.analysis_available", false, isWarningOnly: true),
            });
            _controller.SeatedToggle.isOn = true;
            _controller.EyePatchToggle.isOn = true;
            _controller.DebugMarkResponseKeyTested();
            Assert.That(_controller.IsReadyToStart, Is.True, "a warning-only check that fails must never block Start by itself");
        }
    }
}
