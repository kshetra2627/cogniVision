using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using CogniVision.Core.Config;
using CogniVision.Core.Language;
using CogniVision.Core.Legal;
using CogniVision.Core.Strings;

namespace CogniVision.Tests.EditMode
{
    /// <summary>Step 20-partial: config/forbidden_phrases.json and config/app_settings.json
    /// validate against their schemas; ForbiddenPhraseScanner mirrors
    /// analysis/cv_analysis/language_scan.py's scan_text exactly (parity proven against the
    /// same hand-picked examples Python's test_language.py uses); StringTable renders named
    /// placeholders; LegalNoticeContent assembles the Privacy notice and Terms of use content
    /// from the Step 20 staging strings file and app_settings.json's clinician_contact, and
    /// the assembled content itself passes the language scan.</summary>
    public class Step20LanguageAndLegalTests
    {
        private static string StreamingAssetsDir =>
            Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static string ReadConfig(params string[] parts)
        {
            string path = StreamingAssetsDir;
            foreach (var part in parts) path = Path.Combine(path, part);
            return File.ReadAllText(path);
        }

        // ---- schema validation ------------------------------------------------------------

        [Test]
        public void AppSettingsConfig_ValidatesAgainstItsSchema()
        {
            var configText = ReadConfig("config", "app_settings.json");
            var schemaText = ReadConfig("config", "schemas", "app_settings.schema.json");
            Assert.DoesNotThrow(() => ConfigLoader.LoadAndValidate("app_settings.json", configText, schemaText));
        }

        [Test]
        public void ForbiddenPhrasesConfig_ValidatesAgainstItsSchema()
        {
            var configText = ReadConfig("config", "forbidden_phrases.json");
            var schemaText = ReadConfig("config", "schemas", "forbidden_phrases.schema.json");
            Assert.DoesNotThrow(() => ConfigLoader.LoadAndValidate("forbidden_phrases.json", configText, schemaText));
        }

        [Test]
        public void StagingLegalStrings_ValidateAgainstStringsEnSchema()
        {
            var configText = ReadConfig("strings", "en_pending_orchestrator_merge.json");
            var schemaText = ReadConfig("config", "schemas", "strings_en.schema.json");
            Assert.DoesNotThrow(() => ConfigLoader.LoadAndValidate("en_pending_orchestrator_merge.json", configText, schemaText));
        }

        // ---- ForbiddenPhraseScanner (mirrors Python test_language.py's examples) ----------

        private static ForbiddenPhraseScanner LoadScanner() =>
            ForbiddenPhraseScanner.Parse(ReadConfig("config", "forbidden_phrases.json"));

        [Test]
        public void Scanner_AllowsTheFourFixedSentencesVerbatim()
        {
            var scanner = LoadScanner();
            Assert.That(scanner.Scan("The result is not reliable enough. Please repeat the test."), Is.Empty);
            Assert.That(scanner.Scan("Screening thresholds are provisional and not clinically validated."), Is.Empty);
        }

        [Test]
        public void Scanner_FlagsEveryOtherGlaucomaMention()
        {
            var scanner = LoadScanner();
            Assert.That(scanner.Scan("glaucoma confirmed"), Is.Not.Empty);
            Assert.That(scanner.Scan("You have glaucoma in your left eye."), Is.Not.Empty);
            Assert.That(scanner.Scan("There is a 42% chance of glaucoma."), Is.Not.Empty);
        }

        [Test]
        public void Scanner_FlagsTrainingClaims()
        {
            var scanner = LoadScanner();
            Assert.That(scanner.Scan("Rehabilitation exercises restore vision over time."), Is.Not.Empty);
            Assert.That(scanner.Scan("Regular training slows glaucoma progression."), Is.Not.Empty);
        }

        [Test]
        public void Scanner_AllowsTrainingModeTerms()
        {
            var scanner = LoadScanner();
            Assert.That(scanner.Scan("Start a training session."), Is.Empty);
            Assert.That(scanner.Scan("Rehabilitation exercises for the left eye."), Is.Empty);
        }

        [Test]
        public void Scanner_FlagsEmDashAndEmoji()
        {
            var scanner = LoadScanner();
            Assert.That(scanner.Scan("Mission complete — well done."), Is.Not.Empty);
            Assert.That(scanner.Scan("Mission complete! \U0001F680"), Is.Not.Empty);
        }

        [Test]
        public void Scanner_PatientScreenAdditionallyForbidsScoresRegionsAndTest()
        {
            var scanner = LoadScanner();
            Assert.That(scanner.Scan("Detection rate: 72%", patientScreen: true), Is.Not.Empty);
            Assert.That(scanner.Scan("Weakness found in Bottom-left", patientScreen: true), Is.Not.Empty);
            Assert.That(scanner.Scan("Press SPACE to start the test", patientScreen: true), Is.Not.Empty);
            Assert.That(scanner.Scan("Press SPACE to start the test", patientScreen: false), Is.Empty);
        }

        // ---- StringTable --------------------------------------------------------------------

        [Test]
        public void StringTable_RendersNamedPlaceholders()
        {
            var table = StringTable.Parse(ReadConfig("strings", "en_pending_orchestrator_merge.json"));
            var rendered = table.Render("privacy.version_date", new Dictionary<string, object> { ["version"] = "1.0", ["date"] = "2026-12-08" });
            Assert.That(rendered, Does.Contain("1.0"));
            Assert.That(rendered, Does.Contain("2026-12-08"));
        }

        [Test]
        public void StringTable_MissingPlaceholderValue_Throws()
        {
            var table = StringTable.Parse(ReadConfig("strings", "en_pending_orchestrator_merge.json"));
            Assert.Throws<KeyNotFoundException>(() => table.Render("privacy.version_date", new Dictionary<string, object>()));
        }

        [Test]
        public void StringTable_UnknownKey_Throws()
        {
            var table = StringTable.Parse(ReadConfig("strings", "en_pending_orchestrator_merge.json"));
            Assert.Throws<KeyNotFoundException>(() => table.GetRaw("no.such.key"));
        }

        // ---- LegalNoticeContent ---------------------------------------------------------

        private static StringTable LoadLegalStrings() => StringTable.Parse(ReadConfig("strings", "en_pending_orchestrator_merge.json"));

        [Test]
        public void PrivacyNotice_IncludesEveryRequiredElement()
        {
            var strings = LoadLegalStrings();
            var contact = new ClinicianContact { OrganisationName = "Example Eye Clinic", ContactName = "Dr. Rivera", Email = "contact@example.org", Phone = "+1 555 0100" };
            var notice = LegalNoticeContent.BuildPrivacyNotice(strings, contact, "1.0", "2026-12-08");

            string joined = string.Join(" ", notice.Paragraphs);
            Assert.That(joined, Does.Contain("No names, no age, and no date of birth"));
            Assert.That(joined, Does.Contain("encrypted database"));
            Assert.That(joined, Does.Contain("clinician accounts"));
            Assert.That(joined, Does.Contain("retention schedule"));
            Assert.That(joined, Does.Contain("administrator account can permanently delete"));
            Assert.That(joined, Does.Contain("does not diagnose glaucoma"));
            Assert.That(joined, Does.Contain("adult patient themselves"));
            Assert.That(joined, Does.Contain("Example Eye Clinic"));
        }

        [Test]
        public void PrivacyNotice_ShowsPlaceholderNoticeWhenContactNotConfigured()
        {
            var strings = LoadLegalStrings();
            var contact = new ClinicianContact();
            var notice = LegalNoticeContent.BuildPrivacyNotice(strings, contact, "1.0", "2026-12-08");

            string joined = string.Join(" ", notice.Paragraphs);
            Assert.That(joined, Does.Contain("have not yet been set up"));
        }

        [Test]
        public void TermsOfUse_IncludesEveryRequiredElement()
        {
            var strings = LoadLegalStrings();
            var contact = new ClinicianContact { OrganisationName = "Example Eye Clinic", ContactName = "Dr. Rivera", Email = "contact@example.org", Phone = "+1 555 0100" };
            var notice = LegalNoticeContent.BuildTermsOfUse(strings, contact, "1.0", "2026-12-08");

            string joined = string.Join(" ", notice.Paragraphs);
            Assert.That(joined, Does.Contain("does not diagnose glaucoma"));
            Assert.That(joined, Does.Contain("adult patient themselves"));
            Assert.That(joined, Does.Contain("Privacy notice"));
        }

        [Test]
        public void PrivacyAndTermsContent_PassTheLanguageScan()
        {
            var strings = LoadLegalStrings();
            var scanner = LoadScanner();
            var contact = new ClinicianContact { OrganisationName = "Example Eye Clinic", ContactName = "Dr. Rivera", Email = "contact@example.org", Phone = "+1 555 0100" };

            var privacy = LegalNoticeContent.BuildPrivacyNotice(strings, contact, "1.0", "2026-12-08");
            var terms = LegalNoticeContent.BuildTermsOfUse(strings, contact, "1.0", "2026-12-08");

            foreach (var paragraph in privacy.Paragraphs)
            {
                Assert.That(scanner.Scan(paragraph), Is.Empty, $"privacy paragraph flagged: {paragraph}");
            }
            foreach (var paragraph in terms.Paragraphs)
            {
                Assert.That(scanner.Scan(paragraph), Is.Empty, $"terms paragraph flagged: {paragraph}");
            }
        }
    }
}
