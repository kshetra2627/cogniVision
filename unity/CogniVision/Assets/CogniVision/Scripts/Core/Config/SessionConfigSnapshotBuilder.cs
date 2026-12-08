using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using CogniVision.Core.Json;

namespace CogniVision.Core.Config
{
    /// <summary>SPEC.md section 3.3 "Snapshot integrity": config_snapshot stores the full
    /// resolved config plus config_sha256, the full display profile JSON, and the resolved
    /// gameplay context (catalog_version, asset_library_version, procgen_algorithm_version,
    /// unity_version, app_version). Galaxy/mission/rocket fields are omitted in this step
    /// (no galaxy system exists until Step 14) -- see DECISIONS.md.</summary>
    public static class SessionConfigSnapshotBuilder
    {
        public static string Build(
            string configJsonText,
            JsonValue displayProfileJson,
            string displayProfileId,
            long assessmentSeed,
            string eye,
            string catalogVersion,
            string assetLibraryVersion,
            string procgenAlgorithmVersion,
            string unityVersion,
            string appVersion)
        {
            var configValue = JsonValue.Parse(configJsonText);

            var root = new Dictionary<string, JsonValue>
            {
                ["config"] = configValue,
                ["config_sha256"] = JsonValue.Of(Sha256Hex(configJsonText)),
                ["display_profile"] = displayProfileJson,
                ["display_profile_id"] = JsonValue.Of(displayProfileId),
                ["assessment_seed"] = JsonValue.Of(assessmentSeed),
                ["eye"] = JsonValue.Of(eye), // SPEC 18.1: eye is on every assessment/training session's config_snapshot
                ["catalog_version"] = JsonValue.Of(catalogVersion),
                ["asset_library_version"] = JsonValue.Of(assetLibraryVersion),
                ["procgen_algorithm_version"] = JsonValue.Of(procgenAlgorithmVersion),
                ["unity_version"] = JsonValue.Of(unityVersion),
                ["app_version"] = JsonValue.Of(appVersion),
            };

            return JsonValue.OfObject(root).Serialize();
        }

        private static string Sha256Hex(string text)
        {
            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
            var sb = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
