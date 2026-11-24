using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace CogniVision.Data.Writer
{
    public enum IdempotentWriteOutcome { Inserted, AlreadyExistsMatching, IntegrityMismatch }

    public sealed class IdempotentWriteResult
    {
        public IdempotentWriteOutcome Outcome;
        public string MismatchDetail; // only set on IntegrityMismatch
    }

    /// <summary>SPEC.md section 16.4: "Each record is written in its own transaction with
    /// INSERT ... ON CONFLICT DO NOTHING, then re-read; if a row with the same identity
    /// exists but differs, the first row is kept and an integrity error is logged. Retrying
    /// the same record any number of times therefore never creates duplicates." One shared
    /// implementation for every table with a stable identity (Trial, SessionEvent,
    /// GameplayEvent, AuditEvent), rather than reimplementing this per repository.</summary>
    public static class IdempotentWriter
    {
        /// <param name="conflictColumns">The columns making up the table's identity (its
        /// PRIMARY KEY or UNIQUE constraint) -- used in the ON CONFLICT clause and to
        /// re-select the row.</param>
        /// <param name="columns">Every column to insert, in a stable order, including the
        /// conflict columns.</param>
        public static IdempotentWriteResult InsertIdempotent(
            SqliteConnection connection,
            string tableName,
            IReadOnlyList<string> conflictColumns,
            IReadOnlyDictionary<string, object> columns)
        {
            using var transaction = connection.BeginTransaction();

            var columnNames = columns.Keys.ToList();
            string colList = string.Join(", ", columnNames);
            string paramList = string.Join(", ", columnNames.Select(c => "$" + c));
            string conflictList = string.Join(", ", conflictColumns);

            int rowsAffected;
            using (var insert = connection.CreateCommand())
            {
                insert.Transaction = transaction;
                insert.CommandText =
                    $"INSERT INTO {tableName} ({colList}) VALUES ({paramList}) ON CONFLICT({conflictList}) DO NOTHING;";
                foreach (var kvp in columns)
                {
                    insert.Parameters.AddWithValue("$" + kvp.Key, kvp.Value ?? System.DBNull.Value);
                }
                rowsAffected = insert.ExecuteNonQuery();
            }

            if (rowsAffected == 1)
            {
                transaction.Commit();
                return new IdempotentWriteResult { Outcome = IdempotentWriteOutcome.Inserted };
            }

            // Row already existed (this is a retry): re-read and compare every column.
            string whereClause = string.Join(" AND ", conflictColumns.Select(c => c + " = $" + c));
            using (var select = connection.CreateCommand())
            {
                select.Transaction = transaction;
                select.CommandText = $"SELECT {colList} FROM {tableName} WHERE {whereClause};";
                foreach (var col in conflictColumns)
                {
                    select.Parameters.AddWithValue("$" + col, columns[col]);
                }
                using var reader = select.ExecuteReader();
                if (!reader.Read())
                {
                    // Should not happen: the DO NOTHING conflict implies a row exists.
                    transaction.Commit();
                    return new IdempotentWriteResult
                    {
                        Outcome = IdempotentWriteOutcome.IntegrityMismatch,
                        MismatchDetail = $"{tableName}: conflicting insert reported but no row found on re-read.",
                    };
                }

                var mismatches = new List<string>();
                for (int i = 0; i < columnNames.Count; i++)
                {
                    string col = columnNames[i];
                    object expected = columns[col] ?? System.DBNull.Value;
                    object actual = reader.IsDBNull(i) ? System.DBNull.Value : reader.GetValue(i);
                    if (!ValuesEqual(expected, actual))
                    {
                        mismatches.Add(col);
                    }
                }

                transaction.Commit();

                if (mismatches.Count == 0)
                {
                    return new IdempotentWriteResult { Outcome = IdempotentWriteOutcome.AlreadyExistsMatching };
                }

                return new IdempotentWriteResult
                {
                    Outcome = IdempotentWriteOutcome.IntegrityMismatch,
                    MismatchDetail = $"{tableName}: identity already exists with different values in column(s): {string.Join(", ", mismatches)}.",
                };
            }
        }

        private static bool ValuesEqual(object expected, object actual)
        {
            if (expected is System.DBNull && actual is System.DBNull) return true;
            if (expected is System.DBNull || actual is System.DBNull) return false;

            // SQLite returns integers as long and reals as double regardless of the
            // managed type they were written with (e.g. an int written, a long read back).
            if (IsNumeric(expected) && IsNumeric(actual))
            {
                return System.Convert.ToDouble(expected) == System.Convert.ToDouble(actual);
            }

            return expected.Equals(actual);
        }

        private static bool IsNumeric(object value) =>
            value is byte || value is short || value is int || value is long ||
            value is float || value is double || value is decimal;
    }
}
