using System.IO;
using NUnit.Framework;
using UnityEngine;
using CogniVision.Core.Config;
using CogniVision.Core.Json;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 0.3 "Startup validation" + section 3.3 cross-field rules.</summary>
    public class ConfigLoaderTests
    {
        private static string StreamingAssetsDir =>
            Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        [Test]
        public void AssessmentLaptopConfig_ValidatesAgainstItsSchema()
        {
            var configText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "assessment_laptop.json"));
            var schemaText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "schemas", "assessment_laptop.schema.json"));

            Assert.DoesNotThrow(() => ConfigLoader.LoadAndValidate("assessment_laptop.json", configText, schemaText));
        }

        [Test]
        public void DisplayProfile_ValidatesAgainstItsSchema()
        {
            var configText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "profiles", "laptop_display_default.json"));
            var schemaText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "schemas", "display_profile.schema.json"));

            Assert.DoesNotThrow(() => ConfigLoader.LoadAndValidate("laptop_display_default.json", configText, schemaText));
        }

        [Test]
        public void DesignTokens_ValidatesAgainstItsSchema()
        {
            var configText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "design_tokens.json"));
            var schemaText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "schemas", "design_tokens.schema.json"));

            Assert.DoesNotThrow(() => ConfigLoader.LoadAndValidate("design_tokens.json", configText, schemaText));
        }

        [Test]
        public void SchemaEnums_ValidatesAgainstItsSchema()
        {
            var configText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "schema_enums.json"));
            var schemaText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "schemas", "schema_enums.schema.json"));

            Assert.DoesNotThrow(() => ConfigLoader.LoadAndValidate("schema_enums.json", configText, schemaText));
        }

        [Test]
        public void StringsEn_ValidatesAgainstItsSchema()
        {
            var configText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "strings", "en.json"));
            var schemaText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "schemas", "strings_en.schema.json"));

            Assert.DoesNotThrow(() => ConfigLoader.LoadAndValidate("en.json", configText, schemaText));
        }

        [Test]
        public void MissingRequiredKey_ThrowsNamingFileAndKey()
        {
            const string schema = "{\"type\":\"object\",\"required\":[\"foo\"],\"properties\":{\"foo\":{\"type\":\"string\"}}}";
            const string badConfig = "{}";

            var ex = Assert.Throws<ConfigValidationException>(() =>
                ConfigLoader.LoadAndValidate("test_file.json", badConfig, schema));

            Assert.That(ex.Message, Does.Contain("test_file.json"));
            Assert.That(ex.Message, Does.Contain("foo"));
        }

        [Test]
        public void UnknownKey_ThrowsWhenAdditionalPropertiesFalse()
        {
            const string schema = "{\"type\":\"object\",\"additionalProperties\":false,\"properties\":{\"foo\":{\"type\":\"string\"}}}";
            const string badConfig = "{\"foo\":\"ok\",\"unexpected\":1}";

            var ex = Assert.Throws<ConfigValidationException>(() =>
                ConfigLoader.LoadAndValidate("test_file.json", badConfig, schema));

            Assert.That(ex.Message, Does.Contain("unexpected"));
        }

        [Test]
        public void WrongType_Throws()
        {
            const string schema = "{\"type\":\"object\",\"properties\":{\"count\":{\"type\":\"integer\"}}}";
            const string badConfig = "{\"count\":\"not a number\"}";

            Assert.Throws<ConfigValidationException>(() =>
                ConfigLoader.LoadAndValidate("test_file.json", badConfig, schema));
        }

        // SPEC 3.3: "Tests: 2000 accepted; 1701 accepted; 1700 rejected; 1500 rejected."
        // (exposure_ms_range[1]=1500, response_grace_ms=200 -- the section 3.1 defaults.)
        [TestCase(2000, true)]
        [TestCase(1701, true)]
        [TestCase(1700, false)]
        [TestCase(1500, false)]
        public void TimeoutMsRule_MatchesSpecTestCases(int timeoutMs, bool expectedValid)
        {
            bool valid = AssessmentConfigRules.IsTimeoutValid(timeoutMs, exposureMsRangeMax: 1500, responseGraceMs: 200);
            Assert.That(valid, Is.EqualTo(expectedValid));
        }

        // SPEC 3.3 [v2.3]: "scenery_asteroids.pass_duration_ms + clear_before_onset_ms >
        // inter_trial_interval_ms[1]" is the reject condition -- using the shipped defaults
        // (500 + 400 = 900) against the shipped ITI max (900): exactly-equal must be accepted
        // ("could just barely fit" is not "could never fit"); one more than the max is rejected.
        [TestCase(900, true)]
        [TestCase(899, false)]
        public void SceneryPassDurationRule_RejectsOnlyWhenItCouldNeverFit(int interTrialIntervalMsMax, bool expectedValid)
        {
            bool valid = AssessmentConfigRules.IsSceneryPassDurationValid(passDurationMs: 500, clearBeforeOnsetMs: 400, interTrialIntervalMsMax: interTrialIntervalMsMax);
            Assert.That(valid, Is.EqualTo(expectedValid));
        }

        // SPEC 3.3 [v2.4]: decorative brightness must stay strictly dimmer than the dimmest
        // target (brightness_range[0]). Using the shipped defaults (0.20/0.25/0.25 vs 0.3).
        [Test]
        public void DecorativeBrightnessRule_AcceptsTheShippedDefaults()
        {
            bool valid = AssessmentConfigRules.IsDecorativeBrightnessValid(
                starStreakMaxBrightness: 0.20, destinationBodyMaxBrightness: 0.25, sceneryMaxBrightness: 0.25, brightnessRangeMin: 0.3);
            Assert.That(valid, Is.True);
        }

        [TestCase(0.30, 0.25, 0.25)] // star streak too bright
        [TestCase(0.20, 0.30, 0.25)] // destination body too bright
        [TestCase(0.20, 0.25, 0.30)] // scenery too bright
        public void DecorativeBrightnessRule_RejectsWhenAnyOneReachesTheDimmestTarget(double starStreak, double destinationBody, double scenery)
        {
            bool valid = AssessmentConfigRules.IsDecorativeBrightnessValid(starStreak, destinationBody, scenery, brightnessRangeMin: 0.3);
            Assert.That(valid, Is.False);
        }
    }
}
