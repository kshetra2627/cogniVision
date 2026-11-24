using Microsoft.Data.Sqlite;

namespace CogniVision.Data.Repositories
{
    public sealed class ApprovedConfigRow
    {
        public string FileName;
        public int VersionNo;
        public string Sha256;
        public string Content;
        public string ApprovedBy;
        public long ApprovedAt;
    }

    /// <summary>SPEC.md section 17.8 config integrity: the trusted record of every approved
    /// version of every protected config file.</summary>
    public static class ApprovedConfigRepository
    {
        public static void Insert(SqliteConnection connection, string fileName, int versionNo, string sha256, string content, string approvedBy, long approvedAtUtcMs)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
INSERT INTO ApprovedConfig (file_name, version_no, sha256, content, approved_by, approved_at)
VALUES ($file_name, $version_no, $sha256, $content, $approved_by, $approved_at);";
            var p = cmd.Parameters;
            p.AddWithValue("$file_name", fileName);
            p.AddWithValue("$version_no", versionNo);
            p.AddWithValue("$sha256", sha256);
            p.AddWithValue("$content", content);
            p.AddWithValue("$approved_by", approvedBy);
            p.AddWithValue("$approved_at", approvedAtUtcMs);
            cmd.ExecuteNonQuery();
        }

        public static ApprovedConfigRow GetLatest(SqliteConnection connection, string fileName)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
SELECT file_name, version_no, sha256, content, approved_by, approved_at
FROM ApprovedConfig WHERE file_name = $file_name ORDER BY version_no DESC LIMIT 1;";
            cmd.Parameters.AddWithValue("$file_name", fileName);
            using var reader = cmd.ExecuteReader();
            if (!reader.Read()) return null;

            return new ApprovedConfigRow
            {
                FileName = reader.GetString(0),
                VersionNo = reader.GetInt32(1),
                Sha256 = reader.GetString(2),
                Content = reader.GetString(3), // allow-literal: SELECT column ordinal, not a tunable value
                ApprovedBy = reader.GetString(4), // allow-literal: SELECT column ordinal, not a tunable value
                ApprovedAt = reader.GetInt64(5), // allow-literal: SELECT column ordinal, not a tunable value
            };
        }
    }
}
