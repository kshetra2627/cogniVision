using System.Collections.Generic;
using CogniVision.Core.Json;

namespace CogniVision.Security
{
    public enum Role { Clinician, Admin }

    public sealed class AccountEntry
    {
        public string Username;
        public Role Role;
        public string WrappedMkHex; // CVK1 blob (SPEC 17.3), hex-encoded for JSON storage
        public bool Disabled;
        public int FailedAttempts;
        public long? LockedUntilUtcMs;
        public int LockoutCount; // how many times this account has been locked (for doubling, SPEC 17.2)
        public long CreatedAtUtcMs;
    }

    public sealed class RecoveryEntry
    {
        public string WrappedMkHex; // CVK1 blob wrapped with the recovery key
    }

    public sealed class BufferedFailure
    {
        public string Username; // "unknown" for a username that doesn't exist
        public long TimestampUtcMs;
    }

    /// <summary>SPEC.md section 17.3: the inner keystore (protected as a whole by DPAPI,
    /// DpapiProtector). Per account: username, role, wrapped_mk, disabled, failed_attempts,
    /// locked_until, created_at; keystore-wide last_seen_utc_ms; one recovery entry; a
    /// buffer of pre-unlock login failures.</summary>
    public sealed class KeystoreData
    {
        public List<AccountEntry> Accounts = new List<AccountEntry>();
        public RecoveryEntry Recovery;
        public long LastSeenUtcMs;
        public List<BufferedFailure> BufferedFailures = new List<BufferedFailure>();
        public int DroppedFailureCount;

        public AccountEntry FindAccount(string username)
        {
            foreach (var a in Accounts)
            {
                if (a.Username == username) return a;
            }
            return null;
        }

        public JsonValue ToJson()
        {
            var accountsArr = new List<JsonValue>();
            foreach (var a in Accounts)
            {
                var obj = new Dictionary<string, JsonValue>
                {
                    ["username"] = JsonValue.Of(a.Username),
                    ["role"] = JsonValue.Of(a.Role == Role.Admin ? "admin" : "clinician"),
                    ["wrapped_mk"] = JsonValue.Of(a.WrappedMkHex),
                    ["disabled"] = JsonValue.Of(a.Disabled),
                    ["failed_attempts"] = JsonValue.Of(a.FailedAttempts),
                    ["locked_until"] = a.LockedUntilUtcMs.HasValue ? JsonValue.Of(a.LockedUntilUtcMs.Value) : JsonValue.Null,
                    ["lockout_count"] = JsonValue.Of(a.LockoutCount),
                    ["created_at"] = JsonValue.Of(a.CreatedAtUtcMs),
                };
                accountsArr.Add(JsonValue.OfObject(obj));
            }

            var failuresArr = new List<JsonValue>();
            foreach (var f in BufferedFailures)
            {
                failuresArr.Add(JsonValue.OfObject(new Dictionary<string, JsonValue>
                {
                    ["username"] = JsonValue.Of(f.Username),
                    ["timestamp"] = JsonValue.Of(f.TimestampUtcMs),
                }));
            }

            var root = new Dictionary<string, JsonValue>
            {
                ["accounts"] = JsonValue.OfArray(accountsArr),
                ["recovery"] = Recovery == null
                    ? JsonValue.Null
                    : JsonValue.OfObject(new Dictionary<string, JsonValue> { ["wrapped_mk"] = JsonValue.Of(Recovery.WrappedMkHex) }),
                ["last_seen_utc_ms"] = JsonValue.Of(LastSeenUtcMs),
                ["buffered_failures"] = JsonValue.OfArray(failuresArr),
                ["dropped_failure_count"] = JsonValue.Of(DroppedFailureCount),
            };
            return JsonValue.OfObject(root);
        }

        public static KeystoreData FromJson(JsonValue json)
        {
            var data = new KeystoreData();
            var obj = json.AsObject();

            foreach (var av in obj["accounts"].AsArray())
            {
                var a = av.AsObject();
                data.Accounts.Add(new AccountEntry
                {
                    Username = a["username"].AsString(),
                    Role = a["role"].AsString() == "admin" ? Role.Admin : Role.Clinician,
                    WrappedMkHex = a["wrapped_mk"].AsString(),
                    Disabled = a["disabled"].AsBool(),
                    FailedAttempts = (int)a["failed_attempts"].AsNumber(),
                    LockedUntilUtcMs = a["locked_until"].Kind == JsonKind.Null ? (long?)null : (long)a["locked_until"].AsNumber(),
                    LockoutCount = (int)a["lockout_count"].AsNumber(),
                    CreatedAtUtcMs = (long)a["created_at"].AsNumber(),
                });
            }

            if (obj["recovery"].Kind != JsonKind.Null)
            {
                data.Recovery = new RecoveryEntry { WrappedMkHex = obj["recovery"].AsObject()["wrapped_mk"].AsString() };
            }

            data.LastSeenUtcMs = (long)obj["last_seen_utc_ms"].AsNumber();

            foreach (var fv in obj["buffered_failures"].AsArray())
            {
                var f = fv.AsObject();
                data.BufferedFailures.Add(new BufferedFailure
                {
                    Username = f["username"].AsString(),
                    TimestampUtcMs = (long)f["timestamp"].AsNumber(),
                });
            }

            data.DroppedFailureCount = (int)obj["dropped_failure_count"].AsNumber();
            return data;
        }
    }
}
