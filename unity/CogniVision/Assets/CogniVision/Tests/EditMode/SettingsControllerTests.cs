using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Json;
using CogniVision.Core.Legal;
using CogniVision.Core.Strings;
using CogniVision.Data;
using CogniVision.Data.DataManagement;
using CogniVision.Data.Migrations;
using CogniVision.Scene.UI;
using CogniVision.Security;
using CogniVision.Session.UI;

namespace CogniVision.Tests.EditMode
{
    /// <summary>HUMAN_CHECKS 2026-12-19: Settings was "too long, Back cut off" as one flat
    /// list; re-sectioned into Accounts/Backup & restore/Export/Organisation contact/About,
    /// with the previously-missing Restore, account list+disable, role choice+confirm
    /// password, and editable clinician contact now wired in. These tests prove each admin-
    /// only section renders only for Role.Admin, and that the two most novel pieces of new
    /// wiring (account creation picking the chosen role, and account disable) actually reach
    /// the real keystore through the real UI button, not just that Build() doesn't throw.</summary>
    public class SettingsControllerTests
    {
        private const string KeyHex = "4c5e8c693fecd39bdcf688850cb32fc568abda52f72817adf7f4c44fd2895dad";
        private const string Actor = "test_admin";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "testdata", "settings_controller"));

        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static JsonValue DesignTokens() => JsonValue.Parse(@"{
            ""colors"": {
                ""panel-navy"": { ""fill"": ""#0d1530"", ""border"": ""#1e2b52"" },
                ""text-primary-dark"": ""#ffffff"",
                ""text-secondary"": ""#7f8db3"",
                ""accent-blue"": { ""glow"": ""#4fb3ff"", ""solid"": ""#2563eb"" },
                ""band-higher"": ""#33d17a"", ""band-mixed"": ""#f0c419"", ""band-lower"": ""#f0554a"", ""band-none"": ""#b8c0d6""
            }
        }");

        private string _dataDir;
        private string _scratchDir;
        private SqliteConnection _conn;
        private GameObject _gameObject;
        private SettingsController _controller;
        private StringTable _strings;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(TestDataDir);
            _dataDir = Path.Combine(TestDataDir, $"data_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_dataDir);
            _scratchDir = Path.Combine(TestDataDir, $"scratch_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_scratchDir);
            _conn = EncryptedConnection.Open(Path.Combine(_dataDir, "cognivision.db"), KeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);
            _strings = StringTable.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "strings", "en.json")));

            _gameObject = new GameObject("SettingsUnderTest");
            _controller = _gameObject.AddComponent<SettingsController>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
            _conn?.Dispose();
            if (_dataDir != null && Directory.Exists(_dataDir)) Directory.Delete(_dataDir, true);
            if (_scratchDir != null && Directory.Exists(_scratchDir)) Directory.Delete(_scratchDir, true);
        }

        private string WriteAppSettingsFixture()
        {
            string path = Path.Combine(_scratchDir, $"app_settings_{Guid.NewGuid():N}.json");
            File.WriteAllText(path, "{\"app_settings_version\":\"1\",\"data_folder_name\":\"data\",\"log_level\":\"info\",\"idle_lock_minutes\":15,\"clinician_contact\":{\"organisation_name\":\"\",\"contact_name\":\"\",\"email\":\"\",\"phone\":\"\"}}");
            return path;
        }

        private KeystoreData BuildAsAdmin(out byte[] mk, string appSettingsFilePath = null)
        {
            var (keystore, generatedMk, _) = KeystoreService.CreateFirstRun("admin1", "correct-horse-battery", 1000);
            mk = generatedMk;
            _controller.Build(
                _strings, DesignTokens(), _conn, keystore, mk, "admin1", Role.Admin, () => { },
                _dataDir, Path.Combine(_dataDir, "data"), appSettingsFilePath ?? WriteAppSettingsFixture(),
                new ClinicianContact(), updated => { });
            return keystore;
        }

        private string FindRowText(string text)
        {
            return _gameObject.GetComponentsInChildren<TextMeshProUGUI>().Select(t => t.text).FirstOrDefault(t => t == text);
        }

        private CogniButton FindButtonByLabel(string label)
        {
            return _gameObject.GetComponentsInChildren<CogniButton>()
                .FirstOrDefault(b => b.GetComponentInChildren<TextMeshProUGUI>().text == label);
        }

        private TMP_InputField FindFieldByPlaceholder(string placeholderText)
        {
            return _gameObject.GetComponentsInChildren<TMP_InputField>()
                .FirstOrDefault(f => f.placeholder is TextMeshProUGUI p && p.text == placeholderText);
        }

        [Test]
        public void Build_AdminRole_RendersAccountsRestoreAndContactSections()
        {
            BuildAsAdmin(out byte[] mk);

            Assert.That(FindRowText(_strings.GetRaw("settings.accounts_title")), Is.Not.Null);
            Assert.That(FindRowText(_strings.GetRaw("settings.restore_title")), Is.Not.Null);
            Assert.That(FindRowText(_strings.GetRaw("settings.contact_title")), Is.Not.Null);
            CryptographicOperations_ZeroMemoryIfNotNull(mk);
        }

        [Test]
        public void Build_ClinicianRole_HidesAdminOnlySections()
        {
            var (keystore, mk, _) = KeystoreService.CreateFirstRun("admin1", "correct-horse-battery", 1000);
            AccountManagementService.CreateAccount(_conn, keystore, mk, "clinician1", "clinician-password-1", Role.Clinician, Role.Admin, Actor, 1000);

            _controller.Build(
                _strings, DesignTokens(), _conn, keystore, mk, "clinician1", Role.Clinician, () => { },
                _dataDir, Path.Combine(_dataDir, "data"), WriteAppSettingsFixture(), new ClinicianContact(), updated => { });

            Assert.That(FindRowText(_strings.GetRaw("settings.accounts_title")), Is.Null);
            Assert.That(FindRowText(_strings.GetRaw("settings.restore_title")), Is.Null);
            Assert.That(FindRowText(_strings.GetRaw("settings.contact_title")), Is.Null);
            CryptographicOperations_ZeroMemoryIfNotNull(mk);
        }

        [Test]
        public void CreateAccountButton_AdminChoosesAdminToggle_NewAccountHasAdminRole()
        {
            var keystore = BuildAsAdmin(out byte[] mk);

            FindFieldByPlaceholder(_strings.GetRaw("settings.new_username_placeholder")).text = "clinician2";
            FindFieldByPlaceholder(_strings.GetRaw("settings.new_password_placeholder")).text = "a-brand-new-password-1";
            FindFieldByPlaceholder(_strings.GetRaw("settings.new_password_confirm_placeholder")).text = "a-brand-new-password-1";
            var adminToggle = _gameObject.GetComponentsInChildren<UnityEngine.UI.Toggle>()
                .First(t => t.transform.parent.GetComponentInChildren<TextMeshProUGUI>().text == _strings.GetRaw("settings.new_account_admin_toggle"));
            adminToggle.isOn = true;

            FindButtonByLabel(_strings.GetRaw("settings.create_account_button")).OnPointerClick(null);

            var created = keystore.FindAccount("clinician2");
            Assert.That(created, Is.Not.Null);
            Assert.That(created.Role, Is.EqualTo(Role.Admin));
            CryptographicOperations_ZeroMemoryIfNotNull(mk);
        }

        [Test]
        public void CreateAccountButton_PasswordsDoNotMatch_NoAccountCreated()
        {
            var keystore = BuildAsAdmin(out byte[] mk);

            FindFieldByPlaceholder(_strings.GetRaw("settings.new_username_placeholder")).text = "clinician3";
            FindFieldByPlaceholder(_strings.GetRaw("settings.new_password_placeholder")).text = "password-one-1";
            FindFieldByPlaceholder(_strings.GetRaw("settings.new_password_confirm_placeholder")).text = "password-two-1";

            FindButtonByLabel(_strings.GetRaw("settings.create_account_button")).OnPointerClick(null);

            Assert.That(keystore.FindAccount("clinician3"), Is.Null);
            CryptographicOperations_ZeroMemoryIfNotNull(mk);
        }

        [Test]
        public void DisableAccountButton_SecondAdmin_DisablesIt()
        {
            string appSettingsFilePath = WriteAppSettingsFixture();
            // Create admin2 BEFORE the one and only Build() call -- SettingsController.Build
            // adds a fresh ClinicianScrollScreen to the gameObject each time it runs, so a
            // second Build() call on the same controller instance would leave this test
            // reading the first (stale) screen's Content instead of a rebuilt one.
            var (keystore, mk, _) = KeystoreService.CreateFirstRun("admin1", "correct-horse-battery", 1000);
            AccountManagementService.CreateAccount(_conn, keystore, mk, "admin2", "second-admin-password", Role.Admin, Role.Admin, Actor, 2000);
            _controller.Build(
                _strings, DesignTokens(), _conn, keystore, mk, "admin1", Role.Admin, () => { },
                _dataDir, Path.Combine(_dataDir, "data"), appSettingsFilePath, new ClinicianContact(), updated => { });

            // Both admin1 and admin2 are active accounts and each gets its own Disable button
            // in source order (one row + one button per account) -- find admin2's specifically
            // by its position right after admin2's own listing row, rather than assuming
            // there is only one Disable button on screen.
            var content = _gameObject.GetComponent<CogniVision.Session.UI.ClinicianScrollScreen>().Content;
            int admin2RowIndex = Enumerable.Range(0, content.childCount)
                .First(i => content.GetChild(i).GetComponent<TextMeshProUGUI>()?.text.StartsWith("admin2 -") == true);
            var admin2DisableButton = content.GetChild(admin2RowIndex + 1).GetComponent<CogniButton>();
            Assert.That(admin2DisableButton, Is.Not.Null);
            admin2DisableButton.OnPointerClick(null);

            Assert.That(keystore.FindAccount("admin2").Disabled, Is.True);
            Assert.That(keystore.FindAccount("admin1").Disabled, Is.False);
            CryptographicOperations_ZeroMemoryIfNotNull(mk);
        }

        [Test]
        public void SaveContactButton_WritesToAppSettingsFile_AndUpdatesInMemoryContact()
        {
            string appSettingsFilePath = WriteAppSettingsFixture();
            ClinicianContact updatedContact = null;
            var (keystore, mk, _) = KeystoreService.CreateFirstRun("admin1", "correct-horse-battery", 1000);
            _controller.Build(
                _strings, DesignTokens(), _conn, keystore, mk, "admin1", Role.Admin, () => { },
                _dataDir, Path.Combine(_dataDir, "data"), appSettingsFilePath, new ClinicianContact(), updated => updatedContact = updated);

            FindFieldByPlaceholder(_strings.GetRaw("settings.contact_organisation_placeholder")).text = "Example Eye Clinic";
            FindFieldByPlaceholder(_strings.GetRaw("settings.contact_email_placeholder")).text = "clinic@example.test";

            FindButtonByLabel(_strings.GetRaw("settings.contact_save_button")).OnPointerClick(null);

            Assert.That(updatedContact, Is.Not.Null);
            Assert.That(updatedContact.OrganisationName, Is.EqualTo("Example Eye Clinic"));
            var rewritten = JsonValue.Parse(File.ReadAllText(appSettingsFilePath));
            Assert.That(rewritten.AsObject()["clinician_contact"].AsObject()["organisation_name"].AsString(), Is.EqualTo("Example Eye Clinic"));
            CryptographicOperations_ZeroMemoryIfNotNull(mk);
        }

        private static void CryptographicOperations_ZeroMemoryIfNotNull(byte[] bytes)
        {
            if (bytes != null) System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);
        }
    }
}
