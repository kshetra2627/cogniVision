using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Json;
using CogniVision.Data.Repositories;

namespace CogniVision.Data.ConfigIntegrity
{
    public enum TamperCheckStatus
    {
        NoApprovedVersionYet,
        Matches,
        Tampered,
        ApprovedRecordDamaged, // [v2.7] record self-check failed
    }

    public sealed class TamperCheckResult
    {
        public TamperCheckStatus Status;
        public ApprovedConfigRow LatestApproved;
        public string CurrentSha256;
    }

    public sealed class ApprovalDiffResult
    {
        public bool FormattingOnly; // hash changed but no parsed-value changed
        public List<string> ChangedPaths; // "path: old -> new", sorted
    }

    /// <summary>SPEC.md section 17.8: config files must not change silently between
    /// sessions. "Read once, check once, use the same bytes" is the caller's
    /// responsibility (this service only hashes/compares/diffs the bytes it is given).</summary>
    public static class ConfigIntegrityService
    {
        public static string ComputeSha256Hex(byte[] bytes)
        {
            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(bytes);
            var sb = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash)
            {
                sb.Append(b.ToString("x2"));
            }
            return sb.ToString();
        }

        /// <summary>[v2.7] record self-check: re-hash the stored content and compare to the
        /// stored sha256 before trusting it as "the approved version".</summary>
        public static TamperCheckResult CheckForTamper(SqliteConnection connection, string fileName, byte[] currentFileBytes)
        {
            string currentSha = ComputeSha256Hex(currentFileBytes);
            var latest = ApprovedConfigRepository.GetLatest(connection, fileName);

            if (latest == null)
            {
                return new TamperCheckResult { Status = TamperCheckStatus.NoApprovedVersionYet, CurrentSha256 = currentSha };
            }

            string recomputedStoredSha = ComputeSha256Hex(Encoding.UTF8.GetBytes(latest.Content));
            if (recomputedStoredSha != latest.Sha256)
            {
                return new TamperCheckResult { Status = TamperCheckStatus.ApprovedRecordDamaged, LatestApproved = latest, CurrentSha256 = currentSha };
            }

            return new TamperCheckResult
            {
                Status = currentSha == latest.Sha256 ? TamperCheckStatus.Matches : TamperCheckStatus.Tampered,
                LatestApproved = latest,
                CurrentSha256 = currentSha,
            };
        }

        /// <summary>Admin approval: stores a new ApprovedConfig row. Caller must have
        /// already validated newContentBytes against the file's JSON Schema.</summary>
        public static void Approve(SqliteConnection connection, string fileName, byte[] newContentBytes, string approvedByAdmin, long nowUtcMs)
        {
            var latest = ApprovedConfigRepository.GetLatest(connection, fileName);
            int nextVersion = latest == null ? 1 : latest.VersionNo + 1;
            string content = Encoding.UTF8.GetString(newContentBytes);
            string sha = ComputeSha256Hex(newContentBytes);

            ApprovedConfigRepository.Insert(connection, fileName, nextVersion, sha, content, approvedByAdmin, nowUtcMs);
        }

        /// <summary>SPEC 17.8 approval diff: parse both as JSON, list every changed path
        /// (sorted) as "old → new". Empty diff despite a hash change means formatting-only.</summary>
        public static ApprovalDiffResult ComputeDiff(string oldJsonText, string newJsonText)
        {
            var oldValue = JsonValue.Parse(oldJsonText);
            var newValue = JsonValue.Parse(newJsonText);

            var changes = new List<string>();
            Diff("", oldValue, newValue, changes);
            changes.Sort(StringComparer.Ordinal);

            return new ApprovalDiffResult { FormattingOnly = changes.Count == 0, ChangedPaths = changes };
        }

        private static void Diff(string path, JsonValue oldValue, JsonValue newValue, List<string> changes)
        {
            if (oldValue.Kind != newValue.Kind)
            {
                changes.Add($"{path}: {Describe(oldValue)} → {Describe(newValue)}");
                return;
            }

            switch (oldValue.Kind)
            {
                case JsonKind.Object:
                    var oldKeys = oldValue.AsObject().Keys;
                    var newKeys = newValue.AsObject().Keys;
                    foreach (var key in oldKeys.Union(newKeys).OrderBy(k => k, StringComparer.Ordinal))
                    {
                        string childPath = path.Length == 0 ? key : path + "." + key;
                        bool inOld = oldValue.TryGet(key, out var oldChild);
                        bool inNew = newValue.TryGet(key, out var newChild);
                        if (inOld && inNew)
                        {
                            Diff(childPath, oldChild, newChild, changes);
                        }
                        else if (inOld)
                        {
                            changes.Add($"{childPath}: {Describe(oldChild)} → (removed)");
                        }
                        else
                        {
                            changes.Add($"{childPath}: (absent) → {Describe(newChild)}");
                        }
                    }
                    break;

                case JsonKind.Array:
                    var oldArr = oldValue.AsArray();
                    var newArr = newValue.AsArray();
                    int max = Math.Max(oldArr.Count, newArr.Count);
                    for (int i = 0; i < max; i++)
                    {
                        string childPath = $"{path}[{i}]";
                        if (i < oldArr.Count && i < newArr.Count)
                        {
                            Diff(childPath, oldArr[i], newArr[i], changes);
                        }
                        else if (i < oldArr.Count)
                        {
                            changes.Add($"{childPath}: {Describe(oldArr[i])} → (removed)");
                        }
                        else
                        {
                            changes.Add($"{childPath}: (absent) → {Describe(newArr[i])}");
                        }
                    }
                    break;

                default:
                    if (!ScalarEquals(oldValue, newValue))
                    {
                        changes.Add($"{path}: {Describe(oldValue)} → {Describe(newValue)}");
                    }
                    break;
            }
        }

        private static bool ScalarEquals(JsonValue a, JsonValue b)
        {
            switch (a.Kind)
            {
                case JsonKind.Null: return true;
                case JsonKind.Bool: return a.AsBool() == b.AsBool();
                case JsonKind.Number: return a.AsNumber().Equals(b.AsNumber());
                case JsonKind.String: return a.AsString() == b.AsString();
                default: return false;
            }
        }

        private static string Describe(JsonValue value)
        {
            switch (value.Kind)
            {
                case JsonKind.Null: return "null";
                case JsonKind.Bool: return value.AsBool() ? "true" : "false";
                case JsonKind.Number: return value.AsNumber().ToString(System.Globalization.CultureInfo.InvariantCulture);
                case JsonKind.String: return value.AsString();
                case JsonKind.Array: return "[array]";
                case JsonKind.Object: return "{object}";
                default: return "?";
            }
        }
    }
}
