using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Security;
using CogniVision.Session.UI;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>HUMAN_CHECKS 2026-12-19 PART B item 10: "Render every screen off-screen at
    /// 1920x1080 in a batch test, save to docs/screenshots/ui_redesign/, compare with
    /// reference in the step report." Same manual camera-to-RenderTexture technique as every
    /// other screenshot test in this codebase (Step 07/08/09/12/13) -- ScreenCapture's
    /// WaitForEndOfFrame API does not work in batchmode.</summary>
    public class UiRedesignScreenshotCapture
    {
        private const int Width = 1920;
        private const int Height = 1080;
        private const string KeyHex = "4c5e8c693fecd39bdcf688850cb32fc568abda52f72817adf7f4c44fd2895dad";
        private const string Actor = "test_admin";

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");
        private static string OutDir => Path.Combine(RepoRoot, "docs", "screenshots", "ui_redesign");

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "testdata", "ui_redesign_screenshots"));

        private static JsonValue LoadJson(string folder, string file) =>
            JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, folder, file)));

        private static StringTable LoadStringTable(string folder, string file) =>
            StringTable.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, folder, file)));

        private static void CaptureCameraToPng(Camera camera, string fileName)
        {
            Directory.CreateDirectory(OutDir);
            var rt = new RenderTexture(Width, Height, 24);
            var previousTarget = camera.targetTexture;
            var previousRect = camera.pixelRect;

            camera.targetTexture = rt;
            camera.pixelRect = new Rect(0, 0, Width, Height);

            RenderTexture.active = rt;
            camera.Render();

            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, fileName), tex.EncodeToPNG());

            UnityEngine.Object.Destroy(tex);
            RenderTexture.active = null;
            camera.targetTexture = previousTarget;
            camera.pixelRect = previousRect;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private string _dataDir;
        private SqliteConnection _conn;
        private string _patientId;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(TestDataDir);
            _dataDir = Path.Combine(TestDataDir, $"data_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_dataDir);
            _conn = EncryptedConnection.Open(Path.Combine(_dataDir, "cognivision.db"), KeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);

            _patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, _patientId, "consent-2026-10", Actor, 1000);
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, _patientId, "assessment", "left", "laptop_display", true, 2000, "{}", "laptop_display_default", Actor, 16);
        }

        [TearDown]
        public void TearDown()
        {
            _conn?.Dispose();
            if (_dataDir != null && Directory.Exists(_dataDir)) Directory.Delete(_dataDir, true);
        }

        [UnityTest]
        public IEnumerator CaptureHome()
        {
            var controllerObject = new GameObject("Home");
            var controller = controllerObject.AddComponent<HomeController>();
            controller.Build(LoadStringTable("strings", "en.json"), LoadJson("config", "design_tokens.json"), _conn, 3000, backupReminderDays: 7);
            var screen = controllerObject.GetComponent<ClinicianScrollScreen>();
            try
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                CaptureCameraToPng(screen.RenderCamera, "home.png");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [UnityTest]
        public IEnumerator CapturePatientDetail()
        {
            var controllerObject = new GameObject("PatientDetail");
            var controller = controllerObject.AddComponent<PatientDetailController>();
            controller.Build(LoadStringTable("strings", "en.json"), LoadJson("config", "design_tokens.json"), _conn, _patientId, Role.Admin, Actor);
            var screen = controllerObject.GetComponent<ClinicianScrollScreen>();
            try
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                CaptureCameraToPng(screen.RenderCamera, "patient_detail.png");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [UnityTest]
        public IEnumerator CaptureSettings()
        {
            string appSettingsFilePath = Path.Combine(_dataDir, "app_settings_fixture.json");
            File.WriteAllText(appSettingsFilePath, "{\"app_settings_version\":\"1\",\"data_folder_name\":\"data\",\"log_level\":\"info\",\"idle_lock_minutes\":15,\"clinician_contact\":{\"organisation_name\":\"\",\"contact_name\":\"\",\"email\":\"\",\"phone\":\"\"}}");
            var (keystore, mk, _) = KeystoreService.CreateFirstRun("admin1", "correct-horse-battery", 1000);

            var controllerObject = new GameObject("Settings");
            var controller = controllerObject.AddComponent<SettingsController>();
            controller.Build(
                LoadStringTable("strings", "en.json"), LoadJson("config", "design_tokens.json"), _conn, keystore, mk, "admin1", Role.Admin, () => { },
                _dataDir, Path.Combine(_dataDir, "data"), appSettingsFilePath, new CogniVision.Core.Legal.ClinicianContact(), updated => { });
            var screen = controllerObject.GetComponent<ClinicianScrollScreen>();
            try
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                CaptureCameraToPng(screen.RenderCamera, "settings.png");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
                System.Security.Cryptography.CryptographicOperations.ZeroMemory(mk);
            }
        }

        // No CaptureSystemCheck: SystemCheckController builds its own ScreenSpaceOverlay
        // canvas (fixed 2026-12-18 to add the GraphicRaycaster it was missing) rather than
        // reusing ClinicianScrollScreen's WorldSpace canvas + dedicated RenderCamera --
        // ClinicianScrollScreen's own doc comment explains why ScreenSpaceCamera/Overlay
        // canvases render blank under this manual camera-to-RenderTexture technique
        // (DECISIONS.md "Step 13 screenshot bug"). Capturing it would need a different
        // technique, out of scope for this pass.

        [UnityTest]
        public IEnumerator CaptureStartSession()
        {
            var controllerObject = new GameObject("StartSession");
            var controller = controllerObject.AddComponent<StartSessionController>();
            controller.Build(LoadStringTable("strings", "en.json"), LoadJson("config", "design_tokens.json"));
            var screen = controllerObject.GetComponent<ClinicianScrollScreen>();
            try
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                CaptureCameraToPng(screen.RenderCamera, "start_session.png");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }
    }
}
