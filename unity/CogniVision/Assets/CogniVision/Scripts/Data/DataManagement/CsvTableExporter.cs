using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Data.Sqlite;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 17.7: every export CSV (sessions/trials/events/
    /// gameplay_sessions/gameplay_events) is a plain dump of the matching rows. This reads
    /// columns via PRAGMA table_info rather than a hand-typed column list, so a future
    /// schema change (a new column) is picked up automatically instead of silently dropped
    /// from exports -- the column SET is schema-driven, not a literal list in this file.</summary>
    public static class CsvTableExporter
    {
        public static string ExportByIdList(SqliteConnection connection, string tableName, string whereColumn, IReadOnlyList<string> ids)
        {
            var columns = GetColumns(connection, tableName);
            var sb = new StringBuilder();
            sb.Append(string.Join(",", columns.Select(EscapeCsvField))).Append("\r\n");

            if (ids.Count == 0)
            {
                return sb.ToString();
            }

            using var cmd = connection.CreateCommand();
            var paramNames = new List<string>();
            for (int i = 0; i < ids.Count; i++)
            {
                string p = $"$id{i}";
                paramNames.Add(p);
                cmd.Parameters.AddWithValue(p, ids[i]);
            }
            cmd.CommandText = $"SELECT {string.Join(",", columns)} FROM {tableName} " +
                               $"WHERE {whereColumn} IN ({string.Join(",", paramNames)});";

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var fields = new string[columns.Count];
                for (int c = 0; c < columns.Count; c++)
                {
                    fields[c] = reader.IsDBNull(c) ? string.Empty : EscapeCsvField(reader.GetValue(c).ToString());
                }
                sb.Append(string.Join(",", fields)).Append("\r\n");
            }
            return sb.ToString();
        }

        private static List<string> GetColumns(SqliteConnection connection, string tableName)
        {
            var columns = new List<string>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"PRAGMA table_info({tableName});";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                columns.Add(reader.GetString(1));
            }
            return columns;
        }

        private static string EscapeCsvField(string value)
        {
            if (value == null) return string.Empty;
            bool needsQuoting = value.Contains(",") || value.Contains("\"") || value.Contains("\n") || value.Contains("\r");
            if (!needsQuoting) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
