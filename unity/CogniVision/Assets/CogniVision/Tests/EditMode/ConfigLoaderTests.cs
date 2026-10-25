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
    }
}
