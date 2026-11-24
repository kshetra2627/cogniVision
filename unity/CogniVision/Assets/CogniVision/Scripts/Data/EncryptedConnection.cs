using System;
using Microsoft.Data.Sqlite;
using CogniVision.Security;

namespace CogniVision.Data
{
    /// <summary>
    /// Opens a SQLCipher-4-compatible encrypted SQLite connection via SQLite3 Multiple Ciphers
    /// (SQLite3MC.PCLRaw.bundle), using the raw-key interface from SPEC.md section 4.1.
    /// SQLite3MC requires PRAGMA cipher / PRAGMA legacy to be issued BEFORE PRAGMA key, which
    /// differs from the SPEC's SQLCipher-authored ordering (PRAGMA key first) -- see
    /// DECISIONS.md and docs/step_reports/step_01.md for the exact adapted order and why.
    /// </summary>
    public static class EncryptedConnection
    {
        private static bool _providerRegistered;

        public static void EnsureProviderRegistered()
        {
            if (_providerRegistered)
            {
                return;
            }

            SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_sqlite3mc());
            _providerRegistered = true;
        }

        /// <summary>
        /// keyHex32Bytes must be exactly 64 lowercase hex characters (32 raw bytes), per SPEC 4.1.
        /// isWriter selects whether PRAGMA journal_mode=WAL is set (Unity writer connection only;
        /// Python's read-only connection must never set WAL, per SPEC 4.1 / 2.4).
        /// Throws SqliteException if the key is wrong (fails at the SELECT count(*) step).
        /// </summary>
        public static SqliteConnection Open(string dbPath, string keyHex32Bytes, bool isWriter)
        {
            if (keyHex32Bytes == null || keyHex32Bytes.Length != SecurityConstants.RawKeyHexChars)
            {
                throw new ArgumentException("keyHex32Bytes must be exactly RawKeyHexChars hex characters.", nameof(keyHex32Bytes));
            }

            EnsureProviderRegistered();

            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                // Pooling keeps the native handle open after Dispose() for reuse, which would
                // leave the file (and its WAL/SHM siblings) briefly locked -- wrong for a
                // single-writer encrypted DB that later steps need to close, move or replace
                // (backup/restore, SPEC 17.7) immediately after Dispose().
                Pooling = false,
            };

            var connection = new SqliteConnection(builder.ConnectionString);
            connection.Open();

            try
            {
                Execute(connection, "PRAGMA cipher = 'sqlcipher';");
                Execute(connection, $"PRAGMA legacy = {SecurityConstants.SqlCipherCompatibilityVersion};");
                Execute(connection, $"PRAGMA legacy_page_size = {SecurityConstants.SqlCipherLegacyPageSize};");
                Execute(connection, $"PRAGMA key = \"x'{keyHex32Bytes}'\";");

                // Verifies the key: throws SqliteException on a wrong or missing key.
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = "SELECT count(*) FROM sqlite_master;";
                    cmd.ExecuteScalar();
                }

                Execute(connection, "PRAGMA foreign_keys = ON;");
                Execute(connection, "PRAGMA secure_delete = ON;");

                if (isWriter)
                {
                    Execute(connection, "PRAGMA journal_mode = WAL;");
                }
            }
            catch
            {
                connection.Dispose();
                throw;
            }

            return connection;
        }

        private static void Execute(SqliteConnection connection, string sql)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }
    }
}
