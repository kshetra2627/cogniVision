using System;
using System.IO;
using NUnit.Framework;
using CogniVision.Security;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 17.3/17.5: the inner keystore, DPAPI-protected, written
    /// atomically to &lt;app_root&gt;/keystore.dat. Real file I/O and real DPAPI (current
    /// Windows user), not mocked.</summary>
    public class KeystoreFileStoreTests
    {
        private static string TestRootDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "keystore_file_store", Guid.NewGuid().ToString("N")));

        [Test]
        public void Exists_NoFileYet_ReturnsFalse()
        {
            Assert.That(KeystoreFileStore.Exists(TestRootDir), Is.False);
        }

        [Test]
        public void SaveThenLoad_RoundTripsRealDataThroughRealDpapi()
        {
            string dir = TestRootDir;
            var (keystore, mk, _) = KeystoreService.CreateFirstRun("admin_one", "correct-horse-battery", 1000);

            KeystoreFileStore.Save(dir, keystore);
            Assert.That(KeystoreFileStore.Exists(dir), Is.True);

            var loaded = KeystoreFileStore.Load(dir);
            Assert.That(loaded.Accounts.Count, Is.EqualTo(1));
            Assert.That(loaded.Accounts[0].Username, Is.EqualTo("admin_one"));

            var loginResult = KeystoreService.TryLogin(loaded, "admin_one", "correct-horse-battery", 2000);
            Assert.That(loginResult.Success, Is.True);
            CollectionAssert.AreEqual(mk, loginResult.Mk);
        }

        [Test]
        public void SaveTwice_SecondSaveReplacesTheFirst_NeverLeavesATempFile()
        {
            string dir = TestRootDir;
            var (keystore, _, _) = KeystoreService.CreateFirstRun("admin_one", "correct-horse-battery", 1000);
            KeystoreFileStore.Save(dir, keystore);

            keystore.LastSeenUtcMs = 99999;
            KeystoreFileStore.Save(dir, keystore); // exercises the File.Replace path, not just the first-save Move path

            var loaded = KeystoreFileStore.Load(dir);
            Assert.That(loaded.LastSeenUtcMs, Is.EqualTo(99999));
            Assert.That(File.Exists(Path.Combine(dir, "keystore.dat.tmp")), Is.False);
        }
    }
}
