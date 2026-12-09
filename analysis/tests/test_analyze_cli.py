"""SPEC.md Step 8 (section 22) exit criteria: happy-path end-to-end test and failure paths
(wrong DB key -> exit 3, session not found -> exit 4) for analyze.py as a real subprocess,
driven exactly as Unity would per section 2.4's contract."""
import json
import subprocess
import sys
from pathlib import Path

import pytest
import sqlcipher3

from cv_analysis import security_constants

REPO_ROOT = Path(__file__).resolve().parent.parent.parent
ANALYZE_PY = REPO_ROOT / "analysis" / "analyze.py"
TEST_KEY_HEX = "7f3a9c1e5b8d2046af0c73e91b5d8a2f6c4e0b9d1a7f3c5e8b2d4061937fae5c"
WRONG_KEY_HEX = "0" * security_constants.RAW_KEY_HEX_CHARS


@pytest.fixture()
def fixture_db(tmp_path):
    db_path = tmp_path / "cognivision.db"
    conn = sqlcipher3.connect(str(db_path))
    conn.execute(f"PRAGMA key = \"x'{TEST_KEY_HEX}'\";")
    conn.execute(f"PRAGMA cipher_compatibility = {security_constants.SQLCIPHER_COMPATIBILITY_VERSION};")
    conn.execute("SELECT count(*) FROM sqlite_master;")

    conn.execute("""
        CREATE TABLE Session (
            session_id TEXT PRIMARY KEY, patient_id TEXT, mode TEXT, eye TEXT, platform TEXT,
            status TEXT, early_exit INTEGER, config_snapshot TEXT, planned_trial_count INTEGER
        );
    """)
    conn.execute("""
        CREATE TABLE Trial (
            session_id TEXT, trial_id INTEGER, region TEXT, trial_validity TEXT,
            response_validity TEXT, detected INTEGER, reaction_time_ms INTEGER, phase TEXT
        );
    """)
    conn.execute("CREATE TABLE SessionEvent (session_id TEXT, event_type TEXT, phase TEXT);")

    config_snapshot = {
        "config": {
            "config_version": "2.10",
            "bands": {"higher_min": 0.8, "mixed_min": 0.6},
            "quality": {"max_invalid_ratio": 0.1, "max_focus_losses": 2, "max_stray_presses": 20, "max_long_holds": 3},
            "confirmation": {
                "trigger_min_not_detected": 2, "trials_per_region": 4, "control_trials": 4,
                "max_extra_trials": 24, "confirm_min_not_detected": 3,
            },
            "screening": {
                "laptop_display": {
                    "hemifield_diff_min": 0.25, "min_trials_per_half": 12,
                    "overall_rate_min": 0.70, "between_eye_diff_min": 0.20, "visit_window_hours": 24,
                },
            },
        },
        "config_sha256": "abc123",
        "display_profile_id": "laptop_display_default",
        "assessment_seed": 42,
        "catalog_version": "1.0",
        "asset_library_version": "1.0",
        "procgen_algorithm_version": "1.0",
        "unity_version": "6000.3.27f1",
        "app_version": "0.1.0",
    }

    conn.execute(
        "INSERT INTO Session VALUES ('sess-1', 'CV-ABC123', 'assessment', 'left', 'laptop_display', 'complete', 0, ?, 2);",
        (json.dumps(config_snapshot),),
    )
    conn.execute("INSERT INTO Trial VALUES ('sess-1', 1, 'UL', 'valid', 'valid', 1, 500, 'main');")
    conn.execute("INSERT INTO Trial VALUES ('sess-1', 2, 'U', 'valid', 'none', 0, NULL, 'main');")
    conn.commit()
    conn.close()
    return db_path


def run_analyze(db_path, session_id, key_hex):
    proc = subprocess.run(
        [sys.executable, str(ANALYZE_PY), "--session", session_id, "--db", str(db_path), "--key-stdin"],
        input=key_hex + "\n",
        capture_output=True,
        text=True,
        timeout=30,
    )
    return proc


def test_happy_path_end_to_end(fixture_db):
    proc = run_analyze(fixture_db, "sess-1", TEST_KEY_HEX)

    assert proc.returncode == 0, proc.stderr
    envelope = json.loads(proc.stdout)
    assert "report" in envelope
    assert "detection_map_png_base64" in envelope

    report = envelope["report"]
    assert report["session_id"] == "sess-1"
    assert report["patient_id"] == "CV-ABC123"
    assert report["total_trials"] == 2
    assert report["detected_trials"] == 1
    assert report["missed_trials"] == 1
    assert report["quality_flag"] == "ok"
    assert len(report["regions"]) == 8
    assert len(report["detection_map"]) == 8
    assert report["eye"] == "left"
    assert report["confirmation_results"] is None  # no phase=confirmation trials logged
    assert report["screening"]["result"] == "REPEAT_TEST"  # too few trials per hemifield
    assert report["screening"]["thresholds_provisional"] is True


def test_wrong_key_exits_3(fixture_db):
    proc = run_analyze(fixture_db, "sess-1", WRONG_KEY_HEX)
    assert proc.returncode == 3
    assert proc.stdout == ""  # SPEC 2.4: nothing but the JSON envelope on stdout, ever


def test_session_not_found_exits_4(fixture_db):
    proc = run_analyze(fixture_db, "does-not-exist", TEST_KEY_HEX)
    assert proc.returncode == 4
    assert proc.stdout == ""


def test_training_mode_session_is_rejected(fixture_db):
    """SPEC.md section 19.3: analyze.py must never run the assessment-shaped report
    pipeline on a training session -- Unity builds and stores that report itself. This is
    a defensive guard, not the normal path (step 14)."""
    conn = sqlcipher3.connect(str(fixture_db))
    conn.execute(f"PRAGMA key = \"x'{TEST_KEY_HEX}'\";")
    conn.execute(f"PRAGMA cipher_compatibility = {security_constants.SQLCIPHER_COMPATIBILITY_VERSION};")
    config_snapshot = json.dumps({"config": {"config_version": "2.10"}})
    conn.execute(
        "INSERT INTO Session VALUES ('sess-training', 'CV-ABC123', 'training', 'left', 'laptop_display', 'complete', 0, ?, 1);",
        (config_snapshot,),
    )
    conn.commit()
    conn.close()

    proc = run_analyze(fixture_db, "sess-training", TEST_KEY_HEX)

    assert proc.returncode == 1
    assert proc.stdout == ""  # SPEC 2.4: nothing but the JSON envelope on stdout, ever
    assert "training" in proc.stderr


def test_stdout_is_exactly_one_json_line(fixture_db):
    """SPEC 2.4: 'writes one JSON envelope to stdout and nothing else. All diagnostics go
    to stderr.' A later step's Unity-side parser must be able to trust this."""
    proc = run_analyze(fixture_db, "sess-1", TEST_KEY_HEX)
    assert proc.returncode == 0
    lines = proc.stdout.splitlines()
    assert len(lines) == 1
    json.loads(lines[0])  # must parse as a single JSON object with no trailing garbage
