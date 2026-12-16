using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Json;

namespace CogniVision.Data.Repositories
{
    /// <summary>SPEC.md section 13.4/16.1 step 8: "two assessment sessions of the same
    /// patient, same eye, same platform, quality != invalid, same scene_limits +
    /// target_appearance hash, mode = assessment." `scene_limits`/`target_appearance` are
    /// both just sub-objects of the one assessment config file, so matching the whole
    /// config's own `config_sha256` (already stored on every session's config_snapshot,
    /// SPEC 3.3 "Snapshot integrity") is a conservative, sufficient stand-in for a dedicated
    /// "scene_limits + target_appearance hash" field SPEC names but never actually defines as
    /// a stored column -- see DECISIONS.md.</summary>
    public static class SessionComparisonRepository
    {
        public sealed class ComparableSessionRow
        {
            public string SessionId;
            public long StartedAt;
            public string GalaxyId;
        }

        /// <summary>Empty if `sessionId` is not itself an assessment session (SPEC: "Never
        /// offered for a training session"). Most recent first.</summary>
        public static List<ComparableSessionRow> FindComparableSessions(SqliteConnection connection, string sessionId)
        {
            var result = new List<ComparableSessionRow>();
            var context = SessionRepository.GetContextForQuality(connection, sessionId);
            if (context == null || context.Mode != "assessment") return result;

            string configSha256 = ExtractConfigSha256(context.ConfigSnapshot);
            var candidates = SessionRepository.ListForPatient(connection, context.PatientId);

            foreach (var candidate in candidates)
            {
                if (candidate.SessionId == sessionId) continue;
                if (candidate.Mode != "assessment") continue;
                if (candidate.Eye != context.Eye) continue;
                if (candidate.Platform != context.Platform) continue;
                if (candidate.QualityFlag == null || candidate.QualityFlag == "invalid") continue;

                string candidateSnapshot = SessionRepository.GetConfigSnapshot(connection, candidate.SessionId);
                if (ExtractConfigSha256(candidateSnapshot) != configSha256) continue;

                result.Add(new ComparableSessionRow
                {
                    SessionId = candidate.SessionId,
                    StartedAt = candidate.StartedAt,
                    GalaxyId = GameplaySessionRepository.GetGalaxyId(connection, candidate.SessionId),
                });
            }

            result.Sort((a, b) => b.StartedAt.CompareTo(a.StartedAt));
            return result;
        }

        private static string ExtractConfigSha256(string configSnapshotJson)
        {
            var json = JsonValue.Parse(configSnapshotJson);
            return json.AsObject()["config_sha256"].AsString();
        }
    }
}
