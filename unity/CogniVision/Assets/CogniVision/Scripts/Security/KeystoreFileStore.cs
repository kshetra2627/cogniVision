using System;
using System.IO;
using System.Text;
using CogniVision.Core.Json;

namespace CogniVision.Security
{
    /// <summary>SPEC.md section 17.3/17.4/17.5: `&lt;app_root&gt;/keystore.dat`, the inner
    /// keystore protected as a whole by DPAPI, written atomically (new file in the same
    /// folder, flushed, then `File.Replace` -- "A crash or restart can never reset a
    /// lockout"). `KeystoreService`/`KeystoreData` already do everything except touching a
    /// real file; this is the one place that does.</summary>
    public static class KeystoreFileStore
    {
        public static bool Exists(string appRootDir) => File.Exists(KeystorePath(appRootDir));

        public static KeystoreData Load(string appRootDir)
        {
            byte[] protectedBytes = File.ReadAllBytes(KeystorePath(appRootDir));
            byte[] plaintext = DpapiProtector.Unprotect(protectedBytes);
            string json = Encoding.UTF8.GetString(plaintext);
            return KeystoreData.FromJson(JsonValue.Parse(json));
        }

        /// <summary>SPEC 17.5 "[v2.7] Lockout persistence": "The keystore is saved
        /// atomically: write a new file in the same folder, flush it to disk, then replace
        /// the old file (Windows File.Replace)." On first save (no existing file), a plain
        /// atomic move-into-place is used instead -- File.Replace requires the destination
        /// to already exist.</summary>
        public static void Save(string appRootDir, KeystoreData keystore)
        {
            Directory.CreateDirectory(appRootDir);
            string finalPath = KeystorePath(appRootDir);
            string tempPath = finalPath + ".tmp"; // allow-literal: fixed atomic-write temp suffix, not a tunable value

            string json = keystore.ToJson().Serialize();
            byte[] protectedBytes = DpapiProtector.Protect(Encoding.UTF8.GetBytes(json));

            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(protectedBytes, 0, protectedBytes.Length);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(finalPath))
            {
                File.Replace(tempPath, finalPath, null);
            }
            else
            {
                File.Move(tempPath, finalPath);
            }
        }

        private static string KeystorePath(string appRootDir) => Path.Combine(appRootDir, "keystore.dat"); // allow-literal: SPEC 17.3 fixed file name, not a tunable value
    }
}
