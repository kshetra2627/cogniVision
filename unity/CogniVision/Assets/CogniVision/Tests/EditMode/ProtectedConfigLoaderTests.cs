using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using CogniVision.Data;
using CogniVision.Data.ConfigIntegrity;
using CogniVision.Data.Migrations;
using Microsoft.Data.Sqlite;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 17.8: "On first run, the shipped defaults from
    /// StreamingAssets are copied there and approved. Files in StreamingAssets are never
    /// read after setup." Real file I/O and a real temp encrypted DB, not mocked.</summary>
    public class ProtectedConfigLoaderTests
    {
        private const string TestKeyHex = "1a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b4c5d6e7f809"; // allow-literal: throwaway test DB key, test data only
        private const string Actor = "test_admin";

        private static string TestRootDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "protected_config_loader", Guid.NewGuid().ToString("N")));

        private SqliteConnection _conn;
        private string _dbPath;
        private string _dataDir;
        private string _streamingDir;

        [SetUp]
        public void SetUp()
        {
            string root = TestRootDir;
            _dataDir = Path.Combine(root, "data");
            _streamingDir = Path.Combine(root, "streaming");
            Directory.CreateDirectory(_dataDir);
            Directory.CreateDirectory(Path.Combine(_streamingDir, "config"));

            _dbPath = Path.Combine(root, "test.db");
            _conn = EncryptedConnection.Open(_dbPath, TestKeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);
        }

        [TearDown]
        public void TearDown()
        {
            _conn?.Dispose();
            if (_dbPath != null && File.Exists(_dbPath)) File.Delete(_dbPath);
        }

        private void WriteShippedFile(string relativePath, string content)
        {
            string path = Path.Combine(_streamingDir, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content);
        }

        [Test]
        public void FirstLoad_CopiesShippedFileIntoDataDir_AndApprovesIt()
        {
            WriteShippedFile("config/sample.json", "{\"a\":1}");

            var result = ProtectedConfigLoader.LoadOrInitialize(_conn, _dataDir, _streamingDir, "config/sample.json", Actor, 1000);

            Assert.That((int)result.AsObject()["a"].AsNumber(), Is.EqualTo(1));
            Assert.That(File.Exists(Path.Combine(_dataDir, "config", "sample.json")), Is.True);
        }

        [Test]
        public void SecondLoad_UnchangedFile_Matches_NoThrow()
        {
            WriteShippedFile("config/sample.json", "{\"a\":1}");
            ProtectedConfigLoader.LoadOrInitialize(_conn, _dataDir, _streamingDir, "config/sample.json", Actor, 1000);

            var result = ProtectedConfigLoader.LoadOrInitialize(_conn, _dataDir, _streamingDir, "config/sample.json", Actor, 2000);
            Assert.That((int)result.AsObject()["a"].AsNumber(), Is.EqualTo(1));
        }

        [Test]
        public void FileChangedWithoutReapproval_ThrowsConfigIntegrityException()
        {
            WriteShippedFile("config/sample.json", "{\"a\":1}");
            ProtectedConfigLoader.LoadOrInitialize(_conn, _dataDir, _streamingDir, "config/sample.json", Actor, 1000);

            // Simulate tampering: edit the file in <data_dir> directly, bypassing approval.
            File.WriteAllText(Path.Combine(_dataDir, "config", "sample.json"), "{\"a\":2}");

            Assert.Throws<ConfigIntegrityException>(() =>
                ProtectedConfigLoader.LoadOrInitialize(_conn, _dataDir, _streamingDir, "config/sample.json", Actor, 2000));
        }

        [Test]
        public void ReapprovedChange_IsAcceptedAfterApproval()
        {
            WriteShippedFile("config/sample.json", "{\"a\":1}");
            ProtectedConfigLoader.LoadOrInitialize(_conn, _dataDir, _streamingDir, "config/sample.json", Actor, 1000);

            byte[] newBytes = Encoding.UTF8.GetBytes("{\"a\":2}");
            File.WriteAllBytes(Path.Combine(_dataDir, "config", "sample.json"), newBytes);
            ConfigIntegrityService.Approve(_conn, "config/sample.json", newBytes, Actor, 2000);

            var result = ProtectedConfigLoader.LoadOrInitialize(_conn, _dataDir, _streamingDir, "config/sample.json", Actor, 3000);
            Assert.That((int)result.AsObject()["a"].AsNumber(), Is.EqualTo(2));
        }
    }
}
