using Microsoft.Data.Sqlite;
using CogniVision.Generated;

namespace CogniVision.Data.Migrations
{
    /// <summary>SPEC.md section 4: the full data model. Enum value lists come from the
    /// generated GeneratedEnumChecks class (tools/generate.py from schema_enums.json), never
    /// typed by hand here -- only column names, types and structural (non-enum) constraints
    /// are hand-written, matching section 4.1.</summary>
    public sealed class Migration0001InitialSchema : IMigration
    {
        public int Version => 1;

        public void Apply(SqliteConnection connection)
        {
            Exec(connection, $@"
CREATE TABLE Patient (
    patient_id TEXT PRIMARY KEY,
    created_at INTEGER NOT NULL,
    has_seen_tutorial INTEGER NOT NULL DEFAULT 0 CHECK (has_seen_tutorial IN (0,1)),
    guardian_consent_recorded INTEGER NOT NULL DEFAULT 0 CHECK (guardian_consent_recorded IN (0,1)),
    consent_recorded_at INTEGER,
    consent_version TEXT,
    consent_recorded_by TEXT,
    created_by TEXT NOT NULL
);");

            Exec(connection, $@"
CREATE TABLE Session (
    session_id TEXT PRIMARY KEY,
    patient_id TEXT NOT NULL REFERENCES Patient(patient_id) ON DELETE CASCADE,
    mode TEXT NOT NULL CHECK (mode {GeneratedEnumChecks.SessionModeCheck}),
    platform TEXT NOT NULL CHECK (platform {GeneratedEnumChecks.SessionPlatformCheck}),
    started_at INTEGER NOT NULL,
    ended_at INTEGER,
    config_snapshot TEXT NOT NULL,
    quality_flag TEXT CHECK (quality_flag {GeneratedEnumChecks.SessionQualityFlagCheck} OR quality_flag IS NULL),
    early_exit INTEGER NOT NULL DEFAULT 0 CHECK (early_exit IN (0,1)),
    status TEXT NOT NULL CHECK (status {GeneratedEnumChecks.SessionStatusCheck}),
    report_status TEXT NOT NULL CHECK (report_status {GeneratedEnumChecks.SessionReportStatusCheck}),
    display_profile_id TEXT NOT NULL,
    started_by TEXT NOT NULL,
    planned_trial_count INTEGER NOT NULL
);");

            Exec(connection, $@"
CREATE TABLE Trial (
    trial_id INTEGER NOT NULL,
    session_id TEXT NOT NULL REFERENCES Session(session_id) ON DELETE CASCADE,
    asteroid_id TEXT NOT NULL,
    region TEXT NOT NULL CHECK (region {GeneratedEnumChecks.RegionCheck}),
    angle_deg REAL NOT NULL CHECK (angle_deg >= 0 AND angle_deg < 360), -- allow-literal: SPEC 4.1 exact CHECK, a full turn in degrees
    eccentricity_deg REAL NOT NULL,
    x_pos REAL NOT NULL,
    y_pos REAL NOT NULL,
    size_deg REAL NOT NULL,
    brightness REAL NOT NULL CHECK (brightness BETWEEN 0 AND 1),
    exposure_ms INTEGER NOT NULL CHECK (exposure_ms > 0),
    timeout_ms INTEGER NOT NULL CHECK (timeout_ms > 0),
    stimulus_onset_timestamp INTEGER NOT NULL,
    stimulus_offset_timestamp INTEGER NOT NULL,
    response_time INTEGER,
    reaction_time_ms INTEGER,
    trial_validity TEXT NOT NULL CHECK (trial_validity {GeneratedEnumChecks.TrialValidityCheck}),
    invalid_reason TEXT CHECK (invalid_reason {GeneratedEnumChecks.TrialInvalidReasonCheck} OR invalid_reason IS NULL),
    response_validity TEXT NOT NULL CHECK (response_validity {GeneratedEnumChecks.TrialResponseValidityCheck}),
    detected INTEGER NOT NULL CHECK (detected IN (0,1)),
    response_source TEXT NOT NULL CHECK (response_source {GeneratedEnumChecks.TrialResponseSourceCheck}),
    head_yaw REAL,
    head_pitch REAL,
    head_roll REAL,
    head_warning INTEGER CHECK (head_warning IN (0,1) OR head_warning IS NULL),
    PRIMARY KEY (session_id, trial_id),
    CHECK ((trial_validity = 'valid' AND invalid_reason IS NULL) OR (trial_validity = 'invalid' AND invalid_reason IS NOT NULL)),
    CHECK (detected = 0 OR (trial_validity = 'valid' AND response_validity = 'valid'))
);");

            Exec(connection, $@"
CREATE TABLE GameplaySession (
    gameplay_session_id TEXT PRIMARY KEY,
    patient_id TEXT NOT NULL REFERENCES Patient(patient_id) ON DELETE CASCADE,
    assessment_session_id TEXT NOT NULL UNIQUE REFERENCES Session(session_id) ON DELETE CASCADE,
    galaxy_id TEXT NOT NULL,
    mission_id TEXT NOT NULL,
    rocket_skin_id TEXT NOT NULL,
    chosen_by TEXT NOT NULL CHECK (chosen_by {GeneratedEnumChecks.GameplaySessionChosenByCheck}),
    catalog_version TEXT NOT NULL,
    asset_library_version TEXT NOT NULL,
    procgen_algorithm_version TEXT NOT NULL,
    scene_seed INTEGER NOT NULL,
    mission_status TEXT NOT NULL CHECK (mission_status {GeneratedEnumChecks.GameplaySessionMissionStatusCheck}),
    started_at INTEGER NOT NULL,
    completed_at INTEGER,
    unlocked_content TEXT NOT NULL
);");

            Exec(connection, $@"
CREATE TABLE PlayerProgress (
    patient_id TEXT NOT NULL REFERENCES Patient(patient_id) ON DELETE CASCADE,
    item_type TEXT NOT NULL CHECK (item_type {GeneratedEnumChecks.PlayerProgressItemTypeCheck}),
    item_id TEXT NOT NULL,
    unlocked_at INTEGER NOT NULL,
    unlocked_by_gameplay_session_id TEXT REFERENCES GameplaySession(gameplay_session_id) ON DELETE SET NULL,
    selected INTEGER NOT NULL DEFAULT 0 CHECK (selected IN (0,1)),
    PRIMARY KEY (patient_id, item_type, item_id),
    CHECK (selected = 0 OR item_type = 'rocket_skin')
);");

            Exec(connection, "CREATE UNIQUE INDEX idx_player_progress_selected ON PlayerProgress(patient_id) WHERE selected = 1;");

            Exec(connection, $@"
CREATE TABLE GameplayEvent (
    event_id INTEGER PRIMARY KEY AUTOINCREMENT,
    gameplay_session_id TEXT NOT NULL REFERENCES GameplaySession(gameplay_session_id) ON DELETE CASCADE,
    session_id TEXT NOT NULL REFERENCES Session(session_id) ON DELETE CASCADE,
    event_type TEXT NOT NULL CHECK (event_type {GeneratedEnumChecks.GameplayEventTypeCheck}),
    event_ref TEXT,
    direction TEXT CHECK (direction {GeneratedEnumChecks.RegionCheck} OR direction IS NULL),
    outcome TEXT NOT NULL CHECK (outcome {GeneratedEnumChecks.GameplayEventOutcomeCheck}),
    phase TEXT NOT NULL CHECK (phase {GeneratedEnumChecks.GameplayEventPhaseCheck}),
    event_timestamp INTEGER NOT NULL,
    preceding_trial_id INTEGER,
    CHECK ((event_type = 'scenery_asteroid' AND outcome = 'passed') OR (event_type = 'mission_event' AND outcome = 'played'))
);");

            Exec(connection, $@"
CREATE TABLE SessionEvent (
    event_id INTEGER PRIMARY KEY AUTOINCREMENT,
    event_uuid TEXT NOT NULL UNIQUE,
    session_id TEXT NOT NULL REFERENCES Session(session_id) ON DELETE CASCADE,
    timestamp INTEGER NOT NULL,
    phase TEXT NOT NULL CHECK (phase {GeneratedEnumChecks.SessionEventPhaseCheck}),
    event_type TEXT NOT NULL CHECK (event_type {GeneratedEnumChecks.SessionEventTypeCheck})
);");

            Exec(connection, @"
CREATE TABLE SessionReport (
    session_id TEXT PRIMARY KEY REFERENCES Session(session_id) ON DELETE CASCADE,
    generated_at INTEGER NOT NULL,
    analysis_version TEXT NOT NULL,
    report_json TEXT NOT NULL,
    detection_map_png BLOB
);");

            Exec(connection, $@"
CREATE TABLE AuditEvent (
    audit_id INTEGER PRIMARY KEY AUTOINCREMENT,
    audit_uuid TEXT NOT NULL UNIQUE,
    operation_id TEXT,
    timestamp INTEGER NOT NULL,
    actor TEXT NOT NULL,
    action TEXT NOT NULL CHECK (action {GeneratedEnumChecks.AuditEventActionCheck}),
    target_type TEXT CHECK (target_type {GeneratedEnumChecks.AuditEventTargetTypeCheck} OR target_type IS NULL),
    target_id TEXT,
    outcome TEXT NOT NULL CHECK (outcome {GeneratedEnumChecks.AuditEventOutcomeCheck}),
    detail TEXT
);");

            Exec(connection, @"
CREATE TABLE ApprovedConfig (
    file_name TEXT NOT NULL,
    version_no INTEGER NOT NULL,
    sha256 TEXT NOT NULL,
    content TEXT NOT NULL,
    approved_by TEXT NOT NULL,
    approved_at INTEGER NOT NULL,
    PRIMARY KEY (file_name, version_no)
);");

            Exec(connection, "CREATE INDEX idx_session_patient_started ON Session(patient_id, started_at);");
            Exec(connection, "CREATE INDEX idx_session_event_session ON SessionEvent(session_id);");
            Exec(connection, "CREATE INDEX idx_gameplay_event_session ON GameplayEvent(session_id);");
            Exec(connection, "CREATE INDEX idx_gameplay_session_patient_started ON GameplaySession(patient_id, started_at);");
            Exec(connection, "CREATE INDEX idx_audit_event_timestamp ON AuditEvent(timestamp);");
        }

        private static void Exec(SqliteConnection connection, string sql)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }
    }
}
