using System;
using System.IO;
using NUnit.Framework;
using Microsoft.Data.Sqlite;
using CogniVision.Analysis.Dashboard;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Session;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 16.3/16.4: "Python analysis fails -> report_status =
    /// failed... dashboard shows live counts from Trial rows." BLOCKING BUG found 2026-12-19
    /// (HUMAN_CHECKS): clicking a session whose report failed previously did nothing at all
    /// (ClinicianAppController.ShowResultsForSession parsed a null report_json
    /// unconditionally) -- this proves the real fallback, LiveResultsFallback.cs, actually
    /// computes correct counts straight from Trial rows, with no report_json and no Python
    /// involved at all.</summary>
    public class LiveResultsFallbackTests
    {
        private const string KeyHex = "4c5e8c693fecd39bdcf688850cb32fc568abda52f72817adf7f4c44fd2895dad";
        private const string Actor = "test_admin";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "live_results_fallback"));

        private SqliteConnection _conn;
        private string _dbPath;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(TestDataDir);
            _dbPath = Path.Combine(TestDataDir, $"test_{Guid.NewGuid():N}.db");
            _conn = EncryptedConnection.Open(_dbPath, KeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);
        }

        [TearDown]
        public void TearDown()
        {
            _conn?.Dispose();
            if (_dbPath != null && File.Exists(_dbPath)) File.Delete(_dbPath);
        }

        private static string RealConfigSnapshot()
        {
            string streamingAssetsDir = Path.Combine(UnityEngine.Application.dataPath, "StreamingAssets", "CogniVision");
            string configText = File.ReadAllText(Path.Combine(streamingAssetsDir, "config", "assessment_laptop.json"));
            // SessionConfigSnapshotBuilder wraps the raw config under a "config" key, the
            // same shape LiveResultsFallback.BuildModel parses back out -- a minimal
            // hand-built envelope is enough here since only the "bands" sub-object is read.
            return "{\"config\":" + configText + "}";
        }

        /// <summary>Same real config as RealConfigSnapshot, with min_trials_per_half turned
        /// down from its real default (12) to 1 -- HUMAN_CHECKS 2026-12-20's screening-card
        /// tests below need only a handful of trials per hemifield, not 12+, to stay small.</summary>
        private static string FastScreeningConfigSnapshot()
        {
            string real = RealConfigSnapshot();
            string replaced = real.Replace("\"min_trials_per_half\": 12", "\"min_trials_per_half\": 1");
            Assert.That(replaced, Is.Not.EqualTo(real), "the substitution must actually have matched the real config's current text");
            return replaced;
        }

        private TrialRecord NewTrial(string sessionId, long trialId, string region, string trialValidity, string responseValidity, bool detected, long? reactionTimeMs) =>
            new TrialRecord
            {
                SessionId = sessionId,
                TrialId = trialId,
                AsteroidId = $"asteroid_{trialId}", // allow-literal: synthetic test fixture id, not a SPEC value
                Region = region,
                AngleDeg = 0,
                EccentricityDeg = 10,
                XPos = 0,
                YPos = 0,
                SizeDeg = 1,
                Brightness = 0.5,
                ExposureMs = 200,
                TimeoutMs = 2000,
                StimulusOnsetTimestamp = 1000 + trialId * 3000,
                StimulusOffsetTimestamp = 1200 + trialId * 3000,
                ResponseTime = reactionTimeMs.HasValue ? 1000 + trialId * 3000 + reactionTimeMs.Value : (long?)null,
                ReactionTimeMs = reactionTimeMs,
                TrialValidity = trialValidity,
                InvalidReason = trialValidity == "invalid" ? "focus_lost" : null, // allow-literal: SPEC schema_enums.json fixed value, synthetic test fixture
                ResponseValidity = responseValidity,
                Detected = detected,
                ResponseSource = "keyboard", // allow-literal: SPEC schema_enums.json fixed value
            };

        [Test]
        public void BuildModel_RealTrialRows_ComputesCorrectLiveCounts_NoReportJsonInvolved()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, 2000, RealConfigSnapshot(), "laptop_display_default", Actor, 4);

            TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, 1, "U", "valid", "valid", true, 350));
            TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, 2, "U", "valid", "none", false, null));
            TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, 3, "L", "valid", "late", false, null));
            TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, 4, "L", "invalid", "none", false, null));
            // report_status stays "pending" (SessionRepository.Create's own default) -- no
            // SessionReportRepository.Insert ever runs, exactly like a real analyze.py failure.

            var model = LiveResultsFallback.BuildModel(_conn, sessionId);

            Assert.That(model, Is.Not.Null);
            Assert.That(model.Report, Is.EqualTo(ResultsDashboardViewModel.ReportBadge.Failed));
            Assert.That(model.Eye, Is.EqualTo("left"));
            Assert.That(model.TrialStats.ValidTrials, Is.EqualTo(3), "the invalid trial must be excluded, same as a real report.");
            Assert.That(model.TrialStats.DetectedTrials, Is.EqualTo(1));
            Assert.That(model.TrialStats.MissedTrials, Is.EqualTo(1));
            Assert.That(model.TrialStats.LateTrials, Is.EqualTo(1));
            Assert.That(model.TrialStats.MeanRtMs, Is.EqualTo(350));
            Assert.That(model.DirectionBars, Is.Not.Null.And.Count.EqualTo(8), "every canonical region must appear, even with zero trials.");
        }

        [Test]
        public void BuildModel_UnknownSessionId_ReturnsNull()
        {
            var model = LiveResultsFallback.BuildModel(_conn, "no-such-session");
            Assert.That(model, Is.Null);
        }

        /// <summary>HUMAN_CHECKS 2026-12-20 item 1b: "the screening result card must ALWAYS
        /// show on a completed assessment, computed in C# if Python fails, with a note
        /// 'Detailed report unavailable'." Confirms the fallback now computes a real
        /// screening card (previously always null, DECISIONS.md "deliberately never
        /// computes the screening result cards") with the required disclosure note.</summary>
        [Test]
        public void BuildModel_NormalSession_IncludesScreeningCardWithFallbackNote()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, 2000, FastScreeningConfigSnapshot(), "laptop_display_default", Actor, 6);

            long trialId = 1;
            foreach (var region in new[] { "UL", "U", "UR", "BL", "B", "BR" })
            {
                TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, trialId++, region, "valid", "valid", true, 350));
            }

            var model = LiveResultsFallback.BuildModel(_conn, sessionId);

            Assert.That(model.ThisEyeCard, Is.Not.Null, "a screening card must be computed even when Python never ran");
            Assert.That(model.ThisEyeCard.Result, Is.EqualTo("NO_FURTHER_TESTS_INDICATED"));
            Assert.That(model.ThisEyeCard.Note, Does.Contain("Detailed report unavailable"),
                "the card must disclose it was computed from live counts, not the full analysis report");
        }

        /// <summary>HUMAN_CHECKS 2026-12-20 item 2 (PROVISIONAL rule, DECISIONS.md): "a
        /// person who never responds can't be told apart from total field loss" -- proves
        /// the new rule actually reaches the live screening card end-to-end, not just the
        /// pure ReportStatistics.ComputePerEyeScreening unit (ConfirmationAndScreeningStatisticsTests.cs).</summary>
        [Test]
        public void BuildModel_ZeroResponses_ScreeningCardSaysRepeatTest()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, 2000, FastScreeningConfigSnapshot(), "laptop_display_default", Actor, 6);

            long trialId = 1;
            foreach (var region in new[] { "UL", "U", "UR", "BL", "B", "BR" })
            {
                TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, trialId++, region, "valid", "none", false, null));
            }

            var model = LiveResultsFallback.BuildModel(_conn, sessionId);

            Assert.That(model.ThisEyeCard, Is.Not.Null);
            Assert.That(model.ThisEyeCard.Result, Is.EqualTo("REPEAT_TEST"));
            Assert.That(model.ThisEyeCard.Reasons, Has.Some.Contains("Almost no responses were detected"));
        }

        /// <summary>HUMAN_CHECKS 2026-12-21: "a per-session trial log (each trial: direction,
        /// seen or not seen, reaction time, phase), so a clinician can check how the result
        /// was reached." Proves TrialRepository.ListForTrialLog -- the new query
        /// ClinicianAppController.BuildTrialLog reads from -- returns every trial in the
        /// order they actually ran, with the right fields, regardless of phase.</summary>
        [Test]
        public void ListForTrialLog_ReturnsEveryTrialInOrder_WithCorrectFields()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, 2000, RealConfigSnapshot(), "laptop_display_default", Actor, 3);

            TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, 1, "U", "valid", "valid", true, 350));
            TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, 2, "L", "valid", "none", false, null));
            var confirmationTrial = NewTrial(sessionId, 3, "R", "valid", "late", false, null);
            confirmationTrial.Phase = "confirmation";
            TrialRepository.InsertIdempotent(_conn, confirmationTrial);

            var rows = TrialRepository.ListForTrialLog(_conn, sessionId);

            Assert.That(rows.Count, Is.EqualTo(3));
            Assert.That(rows[0].TrialId, Is.EqualTo(1));
            Assert.That(rows[0].Region, Is.EqualTo("U"));
            Assert.That(rows[0].Detected, Is.True);
            Assert.That(rows[0].ReactionTimeMs, Is.EqualTo(350));
            Assert.That(rows[0].Phase, Is.EqualTo("main"));
            Assert.That(rows[1].Detected, Is.False);
            Assert.That(rows[1].ReactionTimeMs, Is.Null);
            Assert.That(rows[2].Phase, Is.EqualTo("confirmation"), "a confirmation-phase trial must report its real phase, not be silently treated as main");
        }
    }
}
