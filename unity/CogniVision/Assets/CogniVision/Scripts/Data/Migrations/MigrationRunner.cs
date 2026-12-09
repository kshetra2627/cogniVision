using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace CogniVision.Data.Migrations
{
    /// <summary>One numbered schema change, applied inside a transaction (SPEC.md 4
    /// SchemaVersion: "Schema changes are applied by numbered migrations in code, inside a
    /// transaction.").</summary>
    public interface IMigration
    {
        int Version { get; }
        void Apply(SqliteConnection connection);
    }

    /// <summary>The single list of every migration that exists, in the order new ones are
    /// added -- every caller that opens a database uses this list, so adding a migration here
    /// is the only place needed (no call site can silently fall behind another).</summary>
    public static class AllMigrations
    {
        public static readonly IReadOnlyList<IMigration> List = new IMigration[]
        {
            new Migration0001InitialSchema(),
            new Migration0002EyeModeConsentScreening(),
            new Migration0003TrainingRegionLevel(),
        };
    }

    /// <summary>Applies every migration whose Version is greater than the database's current
    /// SchemaVersion, in order, each in its own transaction, then advances SchemaVersion.</summary>
    public static class MigrationRunner
    {
        public static void RunAll(SqliteConnection connection, IReadOnlyList<IMigration> migrations)
        {
            EnsureSchemaVersionTable(connection);
            int current = ReadCurrentVersion(connection);

            var ordered = new List<IMigration>(migrations);
            ordered.Sort((a, b) => a.Version.CompareTo(b.Version));

            foreach (var migration in ordered)
            {
                if (migration.Version <= current) continue;

                using var transaction = connection.BeginTransaction();
                migration.Apply(connection);
                WriteVersion(connection, migration.Version);
                transaction.Commit();
                current = migration.Version;
            }
        }

        private static void EnsureSchemaVersionTable(SqliteConnection connection)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "CREATE TABLE IF NOT EXISTS SchemaVersion (version INTEGER NOT NULL);";
            cmd.ExecuteNonQuery();
        }

        private static int ReadCurrentVersion(SqliteConnection connection)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT version FROM SchemaVersion LIMIT 1;";
            var result = cmd.ExecuteScalar();
            return result == null ? 0 : System.Convert.ToInt32(result);
        }

        private static void WriteVersion(SqliteConnection connection, int version)
        {
            using var del = connection.CreateCommand();
            del.CommandText = "DELETE FROM SchemaVersion;";
            del.ExecuteNonQuery();

            using var ins = connection.CreateCommand();
            ins.CommandText = "INSERT INTO SchemaVersion (version) VALUES ($version);";
            ins.Parameters.AddWithValue("$version", version);
            ins.ExecuteNonQuery();
        }
    }
}
