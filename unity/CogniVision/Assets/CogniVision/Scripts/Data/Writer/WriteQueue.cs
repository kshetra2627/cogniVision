using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace CogniVision.Data.Writer
{
    /// <summary>One queued record awaiting a database write. Attempt must be idempotent
    /// (built on IdempotentWriter or an equivalent ON CONFLICT DO NOTHING insert) so that
    /// calling it any number of times, across any number of sessions, never creates a
    /// duplicate row -- SPEC.md section 16.4.</summary>
    public sealed class PendingWrite
    {
        public string Description;
        public Func<SqliteConnection, bool> Attempt;
        public string EmergencyPayloadJson; // SPEC 16.4: content of the .cvd file if this never lands
        public int RetryCount;
    }

    /// <summary>SPEC.md section 16.4: "All writes go through one background writer queue...
    /// Retry up to failure_handling.db_write_max_retries with db_retry_backoff_ms... If
    /// retries are exhausted, the record stays in the queue and is retried during every
    /// inter-trial interval." This class holds the queue and attempt/retry bookkeeping; the
    /// actual background thread and the inter-trial-interval timing are Unity Update-loop
    /// wiring for a later step (no scene exists yet to wire into -- same deferral pattern as
    /// steps 4 and 5).</summary>
    public sealed class WriteQueue
    {
        private readonly List<PendingWrite> _items = new List<PendingWrite>();

        public int PendingCount => _items.Count;
        public bool AnyStillQueued => _items.Count > 0;
        public IReadOnlyList<PendingWrite> StillQueued => _items;

        public void Enqueue(PendingWrite item) => _items.Add(item);

        /// <summary>Attempts every currently pending item once, in order. A successful
        /// attempt is removed from the queue; a failed one stays, with its retry count
        /// incremented. Returns the items that failed this round.</summary>
        public List<PendingWrite> AttemptAll(SqliteConnection connection)
        {
            var failed = new List<PendingWrite>();
            foreach (var item in _items.ToArray())
            {
                bool succeeded;
                try
                {
                    succeeded = item.Attempt(connection);
                }
                catch
                {
                    succeeded = false;
                }

                if (succeeded)
                {
                    _items.Remove(item);
                }
                else
                {
                    item.RetryCount++;
                    failed.Add(item);
                }
            }
            return failed;
        }

        public static bool HasExhaustedRetries(PendingWrite item, int maxRetries) => item.RetryCount >= maxRetries;

        /// <summary>SPEC 16.4 emergency file: serializes every still-queued item's payload
        /// as a JSON array (caller decides each item's EmergencyPayloadJson shape).</summary>
        public string BuildEmergencyPayloadJsonArray()
        {
            return "[" + string.Join(",", _items.Select(i => i.EmergencyPayloadJson)) + "]";
        }

        public void Clear() => _items.Clear();
    }
}
