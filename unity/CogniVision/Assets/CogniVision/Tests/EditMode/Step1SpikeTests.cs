using System;
using System.IO;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using CogniVision.Data;

namespace CogniVision.Tests.EditMode
{
    /// <summary>
    /// SPEC.md Step 1 (section 22) dependency spike, check (a) and half of (b): prove SQLCipher-4
    /// compatible encryption works end to end via SQLite3 Multiple Ciphers in the real Unity
    /// Windows x64 build, and that the resulting file is interoperable with Python's real
    /// sqlcipher3 package. See docs/step_reports/step_01.md and DECISIONS.md for the full
    /// write-up, including why SQLite3MC was substituted for the deprecated
    /// SQLitePCLRaw.bundle_e_sqlcipher SPEC.md originally named.
    ///
    /// Run order for the cross-language proof (not expressible as a single automated CI step
    /// across two separate test runners -- documented explicitly, run manually in this order):
    ///   1. This Unity EditMode suite (creates testdata/step1_spike/unity_created.db)
    ///   2. analysis/tests/test_step1_spike.py via pytest (creates python_created.db, opens
    ///      unity_created.db and verifies it)
    ///   3. This Unity EditMode suite again (now python_created.db exists; the
    ///      Unity_OpensPythonCreatedDb test verifies it instead of being ignored)
    /// </summary>
    public class Step1SpikeTests
    {
        // Fixed 32-byte (64 hex char) test key. NOT a production secret: used only to prove
        // cross-language SQLCipher-4 interop for this one-time spike. Mirrored in
        // testdata/step1_spike/TEST_KEY_DO_NOT_USE_IN_PRODUCTION.txt and in
        // analysis/tests/test_step1_spike.py.
        private const string TestKeyHex = "15501fc63ac7a2d1098c8facc0d84af1158fba144aae9819c43b7494ef3c0400";
        private const string WrongKeyHex = "0000000000000000000000000000000000000000000000000000000000000000";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "step1_spike"));

        private static string UnityCreatedDbPath => Path.Combine(TestDataDir, "unity_created.db");
        private static string PythonCreatedDbPath => Path.Combine(TestDataDir, "python_created.db");

        [Test]
        public void OnlyOneSqliteNativeLibraryInProject()
        {
            var pluginsRoot = Path.Combine(UnityEngine.Application.dataPath, "Plugins");
            var nativeDlls = Directory.GetFiles(pluginsRoot, "*.dll", SearchOption.AllDirectories);
            var sqliteNatives = Array.FindAll(nativeDlls, p =>
                Path.GetFileName(p).ToLowerInvariant().Contains("sqlite") &&
                !Path.GetFileName(p).ToLowerInvariant().Contains("microsoft.data.sqlite") &&
                !Path.GetFileName(p).ToLowerInvariant().Contains("sqlitepclraw") &&
                !Path.GetFileName(p).ToLowerInvariant().Contains("pclraw.provider"));

            Assert.That(sqliteNatives.Length, Is.EqualTo(1),
                "Expected exactly one SQLite native library (sqlite3mc.dll); found: " + string.Join(", ", sqliteNatives));
            Assert.That(Path.GetFileName(sqliteNatives[0]), Is.EqualTo("sqlite3mc.dll"));
        }

        [Test]
        public void RightKey_CreatesAndReopensDatabase()
        {
            Directory.CreateDirectory(TestDataDir);
            var path = Path.Combine(TestDataDir, "right_key_roundtrip.db");
            if (File.Exists(path)) File.Delete(path);

            using (var conn = EncryptedConnection.Open(path, TestKeyHex, isWriter: true))
            {
                using var create = conn.CreateCommand();
                create.CommandText = "CREATE TABLE t (id INTEGER PRIMARY KEY, value TEXT);";
                create.ExecuteNonQuery();

                using var insert = conn.CreateCommand();
                insert.CommandText = "INSERT INTO t (value) VALUES ('hello');";
                insert.ExecuteNonQuery();
            }

            using (var reopened = EncryptedConnection.Open(path, TestKeyHex, isWriter: false))
            {
                using var select = reopened.CreateCommand();
                select.CommandText = "SELECT value FROM t WHERE id = 1;";
                var value = (string)select.ExecuteScalar();
                Assert.That(value, Is.EqualTo("hello"));
            }
        }

        [Test]
        public void WrongKey_FailsToOpen()
        {
            Directory.CreateDirectory(TestDataDir);
            var path = Path.Combine(TestDataDir, "wrong_key_test.db");
            if (File.Exists(path)) File.Delete(path);

            using (var conn = EncryptedConnection.Open(path, TestKeyHex, isWriter: true))
            {
                using var create = conn.CreateCommand();
                create.CommandText = "CREATE TABLE t (id INTEGER PRIMARY KEY);";
                create.ExecuteNonQuery();
            }

            Assert.Throws<SqliteException>(() =>
            {
                using var conn = EncryptedConnection.Open(path, WrongKeyHex, isWriter: false);
            });
        }

        [Test]
        public void NoKey_FailsToReadData()
        {
            Directory.CreateDirectory(TestDataDir);
            var path = Path.Combine(TestDataDir, "no_key_test.db");
            if (File.Exists(path)) File.Delete(path);

            using (var conn = EncryptedConnection.Open(path, TestKeyHex, isWriter: true))
            {
                using var create = conn.CreateCommand();
                create.CommandText = "CREATE TABLE t (id INTEGER PRIMARY KEY);";
                create.ExecuteNonQuery();
            }

            EncryptedConnection.EnsureProviderRegistered();
            using var plainConn = new SqliteConnection($"Data Source={path}");
            plainConn.Open();
            using var select = plainConn.CreateCommand();
            select.CommandText = "SELECT count(*) FROM sqlite_master;";

            Assert.Throws<SqliteException>(() => select.ExecuteScalar());
        }

        [Test]
        public void Unity_CreatesFixtureForPythonInterop()
        {
            Directory.CreateDirectory(TestDataDir);
            if (File.Exists(UnityCreatedDbPath)) File.Delete(UnityCreatedDbPath);

            using var conn = EncryptedConnection.Open(UnityCreatedDbPath, TestKeyHex, isWriter: true);
            using var create = conn.CreateCommand();
            create.CommandText = "CREATE TABLE interop (id INTEGER PRIMARY KEY, written_by TEXT);";
            create.ExecuteNonQuery();

            using var insert = conn.CreateCommand();
            insert.CommandText = "INSERT INTO interop (written_by) VALUES ('unity');";
            insert.ExecuteNonQuery();
        }

        [Test]
        public void Unity_OpensPythonCreatedDb()
        {
            if (!File.Exists(PythonCreatedDbPath))
            {
                Assert.Ignore(
                    "python_created.db does not exist yet. Run analysis/tests/test_step1_spike.py " +
                    "via pytest first (it creates this file), then re-run this EditMode suite.");
                return;
            }

            using var conn = EncryptedConnection.Open(PythonCreatedDbPath, TestKeyHex, isWriter: false);
            using var select = conn.CreateCommand();
            select.CommandText = "SELECT written_by FROM interop WHERE id = 1;";
            var value = (string)select.ExecuteScalar();
            Assert.That(value, Is.EqualTo("python"));
        }
    }
}
