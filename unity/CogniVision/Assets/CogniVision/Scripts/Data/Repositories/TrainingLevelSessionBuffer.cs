using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Scheduling;

namespace CogniVision.Data.Repositories
{
    /// <summary>SPEC.md section 19.2: "Levels are saved only if the session's overall quality
    /// (section 10) is not invalid -- an invalid training session's level changes are
    /// discarded." Buffers every region's level/consecutive-count entirely in memory during
    /// the session (seeded lazily from TrainingRegionLevelRepository.GetLevel on first touch
    /// per region) and only writes to the repository, once, at session end, if the caller's
    /// computed quality_flag is not "invalid". The same buffered list of level changes is
    /// also what feeds TrainingReportBuilder (SPEC 19.3) -- level-change history for the
    /// report is exactly what this session produced, never re-derived from the DB afterwards.
    ///
    /// Lives in CogniVision.Data (not CogniVision.Core, alongside the pure
    /// TrainingLevelService) because it is the DB-integration point: CogniVision.Core never
    /// references CogniVision.Data (asmdef layering -- Data depends on Core, never the
    /// reverse), so anything touching SqliteConnection/TrainingRegionLevelRepository belongs
    /// here instead.</summary>
    public sealed class TrainingLevelSessionBuffer
    {
        private readonly SqliteConnection _connection;
        private readonly string _patientId;
        private readonly string _eye;
        private readonly string _platform;

        private readonly Dictionary<string, (int level, int consecutive)> _state = new Dictionary<string, (int level, int consecutive)>();
        private readonly List<TrainingLevelChangeRecord> _changes = new List<TrainingLevelChangeRecord>();

        public TrainingLevelSessionBuffer(SqliteConnection connection, string patientId, string eye, string platform)
        {
            _connection = connection;
            _patientId = patientId;
            _eye = eye;
            _platform = platform;
        }

        public IReadOnlyList<TrainingLevelChangeRecord> Changes => _changes;

        public int CurrentLevel(string region) => GetOrLoad(region).level;

        /// <summary>Applies one training trial's outcome to its region's in-memory state and
        /// records a TrainingLevelChangeRecord iff the level actually changed.</summary>
        public void RecordTrial(string region, TrainingTrialOutcome outcome)
        {
            var before = GetOrLoad(region);
            var result = TrainingLevelService.ApplyTrialOutcome(before.level, before.consecutive, outcome);
            _state[region] = (result.NewLevel, result.NewConsecutiveValidDetections);

            if (result.Reason != null && result.NewLevel != before.level)
            {
                _changes.Add(new TrainingLevelChangeRecord(region, before.level, result.NewLevel, result.Reason));
            }
        }

        private (int level, int consecutive) GetOrLoad(string region)
        {
            if (_state.TryGetValue(region, out var existing)) return existing;

            var fromDb = TrainingRegionLevelRepository.GetLevel(_connection, _patientId, _eye, _platform, region);
            var loaded = (fromDb.Level, fromDb.ConsecutiveValidDetections);
            _state[region] = loaded;
            return loaded;
        }

        /// <summary>SPEC 19.2: commit every touched region's final level/consecutive count,
        /// but only if qualityFlag != "invalid". Returns true if it committed, false if the
        /// changes were discarded.</summary>
        public bool CommitIfNotInvalid(string qualityFlag, long nowUtcMs)
        {
            if (qualityFlag == "invalid") return false;

            foreach (var kv in _state)
            {
                TrainingRegionLevelRepository.UpsertLevel(
                    _connection, _patientId, _eye, _platform, kv.Key, kv.Value.level, kv.Value.consecutive, nowUtcMs);
            }
            return true;
        }
    }
}
