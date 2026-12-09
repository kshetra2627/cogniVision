using System.Collections.Generic;
using System.IO;
using CogniVision.Core.Json;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 17.7 [v2.8] restore protocol: "The marker is
    /// &lt;app_root&gt;/restore_state.json -- outside &lt;data_dir&gt;, so it is never moved
    /// with the data... written atomically (new file, flush, replace) after every
    /// step."</summary>
    public static class RestoreSteps
    {
        public const string Started = "started";
        public const string MovedAside = "moved_aside";
        public const string Copied = "copied";
        public const string Rekeyed = "rekeyed";
        public const string Verified = "verified";
    }

    public sealed class RestoreMarker
    {
        public string OperationId;
        public string BackupFolderPath;
        public string PreRestoreFolderName;
        public string Step;

        public JsonValue ToJson()
        {
            return JsonValue.OfObject(new Dictionary<string, JsonValue>
            {
                ["operation_id"] = JsonValue.Of(OperationId),
                ["backup_folder_path"] = JsonValue.Of(BackupFolderPath),
                ["pre_restore_folder_name"] = JsonValue.Of(PreRestoreFolderName),
                ["step"] = JsonValue.Of(Step),
            });
        }

        public static RestoreMarker FromJson(JsonValue json)
        {
            var obj = json.AsObject();
            return new RestoreMarker
            {
                OperationId = obj["operation_id"].AsString(),
                BackupFolderPath = obj["backup_folder_path"].AsString(),
                PreRestoreFolderName = obj["pre_restore_folder_name"].AsString(),
                Step = obj["step"].AsString(),
            };
        }

        /// <summary>SPEC 17.5/17.8's same atomic-write pattern used for the keystore and
        /// ApprovedConfig records: write a new file in the same folder, flush it to disk,
        /// then replace the old file (Windows File.Replace) -- "A crash or restart can
        /// never [see] a mix" of old/new marker content.</summary>
        public static void WriteAtomic(string markerPath, RestoreMarker marker)
        {
            string tmpPath = markerPath + ".tmp"; // allow-literal: a file-extension suffix, not a tunable value
            string json = marker.ToJson().Serialize();

            using (var stream = new FileStream(tmpPath, FileMode.Create, FileAccess.Write))
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(json);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (File.Exists(markerPath))
            {
                File.Replace(tmpPath, markerPath, null);
            }
            else
            {
                File.Move(tmpPath, markerPath);
            }
        }

        public static RestoreMarker ReadIfExists(string markerPath)
        {
            if (!File.Exists(markerPath)) return null;
            return FromJson(JsonValue.Parse(File.ReadAllText(markerPath)));
        }

        public static void Delete(string markerPath)
        {
            if (File.Exists(markerPath)) File.Delete(markerPath);
        }
    }
}
