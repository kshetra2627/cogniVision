#!/usr/bin/env python
"""SPEC.md section 2.4: Unity <-> Python contract.

    python analyze.py --session <session_id> --db <path_to_db> --key-stdin

Reads the 64-hex-char database key from stdin (one line), opens the DB read-only, computes
the Assessment Report (section 16), and writes exactly one JSON envelope to stdout:
    { "report": {...}, "detection_map_png_base64": "<base64 PNG>" }
All diagnostics go to stderr. Python never writes report files to disk.

Exit codes (section 2.4): 0 ok, 1 unexpected error, 2 bad arguments, 3 cannot open DB /
wrong key, 4 session not found, 5 invariant violation.
"""
import argparse
import base64
import json
import os
import sys
from decimal import Decimal

from cv_analysis.db import open_readonly, WrongKeyError
from cv_analysis.detection_map_png import render_detection_map_png
from cv_analysis.report import build_report, recompute_quality_flag
from cv_analysis.security_constants import RAW_KEY_HEX_CHARS

EXIT_OK = 0  # allow-literal: SPEC 2.4 exact exit code
EXIT_UNEXPECTED_ERROR = 1  # allow-literal: SPEC 2.4 exact exit code
EXIT_BAD_ARGUMENTS = 2  # allow-literal: SPEC 2.4 exact exit code
EXIT_CANNOT_OPEN_DB = 3  # allow-literal: SPEC 2.4 exact exit code
EXIT_SESSION_NOT_FOUND = 4  # allow-literal: SPEC 2.4 exact exit code
EXIT_INVARIANT_VIOLATION = 5  # allow-literal: SPEC 2.4 exact exit code


def _parse_args(argv):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--session", required=True, dest="session_id")
    parser.add_argument("--db", required=True, dest="db_path")
    parser.add_argument("--key-stdin", action="store_true", required=True)
    return parser.parse_args(argv)


def _read_key_from_stdin() -> str:
    line = sys.stdin.readline().strip()
    return line


def _fetch_session(conn, session_id):
    row = conn.execute(
        "SELECT patient_id, mode, eye, platform, status, early_exit, config_snapshot, planned_trial_count "
        "FROM Session WHERE session_id = ?;",
        (session_id,),
    ).fetchone()
    return row


def _fetch_trials(conn, session_id):
    rows = conn.execute(
        "SELECT region, trial_validity, response_validity, detected, reaction_time_ms, phase "
        "FROM Trial WHERE session_id = ? ORDER BY trial_id;",
        (session_id,),
    ).fetchall()
    return [
        {
            "region": r[0],
            "trial_validity": r[1],
            "response_validity": r[2],
            "detected": bool(r[3]),  # allow-literal: SELECT column ordinal, not a tunable value
            "reaction_time_ms": r[4],  # allow-literal: SELECT column ordinal, not a tunable value
            "phase": r[5],  # allow-literal: SELECT column ordinal, not a tunable value
        }
        for r in rows
    ]


def _fetch_quality_inputs(conn, session_id):
    def count_event(event_type, phases=None):
        if phases is None:
            query = "SELECT COUNT(*) FROM SessionEvent WHERE session_id = ? AND event_type = ?;"
            params = (session_id, event_type)
        else:
            placeholders = ",".join("?" for _ in phases)
            query = (
                f"SELECT COUNT(*) FROM SessionEvent WHERE session_id = ? AND event_type = ? "
                f"AND phase IN ({placeholders});"
            )
            params = (session_id, event_type, *phases)
        return conn.execute(query, params).fetchone()[0]

    focus_losses = count_event("focus_lost")
    stray_presses = count_event("stray_press", phases=("inter_trial", "pre_first_trial"))
    long_holds = count_event("key_held_long")
    return focus_losses, stray_presses, long_holds


def main(argv=None) -> int:
    try:
        args = _parse_args(sys.argv[1:] if argv is None else argv)
    except SystemExit:
        return EXIT_BAD_ARGUMENTS

    key_hex = _read_key_from_stdin()
    if len(key_hex) != RAW_KEY_HEX_CHARS:
        print("error: key read from stdin is not RAW_KEY_HEX_CHARS hex characters", file=sys.stderr)
        return EXIT_CANNOT_OPEN_DB

    try:
        conn = open_readonly(args.db_path, key_hex)
    except (WrongKeyError, ValueError) as exc:
        print(f"error: cannot open database: {exc}", file=sys.stderr)
        return EXIT_CANNOT_OPEN_DB
    except Exception as exc:  # pragma: no cover - defensive
        print(f"error: unexpected error opening database: {exc}", file=sys.stderr)
        return EXIT_UNEXPECTED_ERROR

    try:
        session_row = _fetch_session(conn, args.session_id)
        if session_row is None:
            print(f"error: session {args.session_id!r} not found", file=sys.stderr)
            return EXIT_SESSION_NOT_FOUND

        patient_id, mode, eye, platform, status, early_exit, config_snapshot_json, planned_trial_count = session_row

        # SPEC.md section 19.3: "A training session never runs the main-phase report
        # pipeline (section 16) at all; it has its own, separate report." That separate
        # report depends on in-session level-change data (SPEC 19.2) that only exists in
        # Unity's in-memory TrainingLevelSessionBuffer -- it is not reconstructable from this
        # read-only DB snapshot. So Unity must never invoke analyze.py for a training-mode
        # session at all (it builds and stores the training report itself); this is a
        # defensive guard against that ever happening by mistake, not the normal path. Reuses
        # EXIT_UNEXPECTED_ERROR (1) rather than inventing a new exit code, since SPEC 2.4's
        # exit code list (0-5) is fixed and this is not one of its named cases.
        if mode == "training":
            print(
                "error: analyze.py does not support mode='training' sessions "
                "(see SPEC.md, Rehabilitation Training Sessions) -- Unity must build and "
                "store the training report itself, never invoke analyze.py for a "
                "training session",
                file=sys.stderr,
            )
            return EXIT_UNEXPECTED_ERROR

        config_snapshot = json.loads(config_snapshot_json)

        trials = _fetch_trials(conn, args.session_id)
        focus_losses, stray_presses, long_holds = _fetch_quality_inputs(conn, args.session_id)

        bands = config_snapshot["config"]["bands"]
        higher_min = Decimal(str(bands["higher_min"]))
        mixed_min = Decimal(str(bands["mixed_min"]))

        invalid_trials = sum(1 for t in trials if t["trial_validity"] == "invalid")
        quality_cfg = config_snapshot["config"]["quality"]
        quality_flag = recompute_quality_flag(
            total_trials=len(trials),
            invalid_trials=invalid_trials,
            early_exit=bool(early_exit),
            focus_losses=focus_losses,
            stray_presses=stray_presses,
            long_holds=long_holds,
            max_invalid_ratio=Decimal(str(quality_cfg["max_invalid_ratio"])),
            max_focus_losses=quality_cfg["max_focus_losses"],
            max_stray_presses=quality_cfg["max_stray_presses"],
            max_long_holds=quality_cfg["max_long_holds"],
        )

        quality_section = {
            "head_movement_warnings": None,
            "early_exit": bool(early_exit),
            "invalid_ratio": float(Decimal(invalid_trials) / Decimal(len(trials))) if trials else None,
            "stray_presses": stray_presses,
            "stray_presses_during_scenery": 0,  # [deferred to Step 10 -- no GameplayEvent/scenery yet]
            "long_holds": long_holds,
            "focus_losses": focus_losses,
            "display_changes": 0,  # [deferred -- not wired until later UI steps]
            "clinician_pauses": 0,  # [deferred -- not wired until later UI steps]
            "low_framerate_trials": 0,  # [deferred -- not wired until later steps]
            "planned_trials": planned_trial_count,
            "scenery_asteroids_shown": 0,
            "mission_events_shown": 0,
        }

        provenance = {
            "config_sha256": config_snapshot.get("config_sha256"),
            "display_profile_id": config_snapshot.get("display_profile_id"),
            "assessment_seed": config_snapshot.get("assessment_seed"),
            "catalog_version": config_snapshot.get("catalog_version"),
            "asset_library_version": config_snapshot.get("asset_library_version"),
            "procgen_algorithm_version": config_snapshot.get("procgen_algorithm_version"),
            "unity_version": config_snapshot.get("unity_version"),
            "app_version": config_snapshot.get("app_version"),
            "config_version": config_snapshot["config"].get("config_version"),
        }

        confirmation_cfg = config_snapshot["config"].get("confirmation")
        confirm_min_not_detected = confirmation_cfg["confirm_min_not_detected"] if confirmation_cfg else None

        screening_cfg = config_snapshot["config"].get("screening", {}).get(platform)
        screening_thresholds = (
            {
                "hemifield_diff_min": Decimal(str(screening_cfg["hemifield_diff_min"])),
                "min_trials_per_half": screening_cfg["min_trials_per_half"],
                "overall_rate_min": Decimal(str(screening_cfg["overall_rate_min"])),
            }
            if screening_cfg
            else None
        )

        report = build_report(
            session_id=args.session_id,
            patient_id=patient_id,
            mode=mode,
            eye=eye,
            platform=platform,
            quality_flag=quality_flag,
            trials=trials,
            bands_higher_min=higher_min,
            bands_mixed_min=mixed_min,
            quality_section=quality_section,
            provenance=provenance,
            confirm_min_not_detected=confirm_min_not_detected,
            screening_thresholds=screening_thresholds,
            comparison=None,  # [deferred -- optional Step 17]
        )

        if report["total_trials"] != report["detected_trials"] + report["missed_trials"] + report["late_trials"] + report["invalid_trials"]:
            print("error: invariant violated: total != detected+missed+late+invalid", file=sys.stderr)
            return EXIT_INVARIANT_VIOLATION
        region_trial_sum = sum(r["trials"] for r in report["regions"])
        if report["valid_trials"] != report["detected_trials"] + report["missed_trials"] + report["late_trials"] or report["valid_trials"] != region_trial_sum:
            print("error: invariant violated: valid_trials mismatch", file=sys.stderr)
            return EXIT_INVARIANT_VIOLATION
        if report["confirmation_results"] is not None:
            for region_row in report["confirmation_results"]["regions"]:
                if region_row["confirmation_trials"] != region_row["detected"] + region_row["not_detected"]:
                    print("error: invariant violated: confirmation_trials != detected+not_detected", file=sys.stderr)
                    return EXIT_INVARIANT_VIOLATION
                if not region_row["flagged"]:
                    print("error: invariant violated: confirmation_results.regions entry with flagged=false", file=sys.stderr)
                    return EXIT_INVARIANT_VIOLATION
        if report["screening"] is not None:
            has_reasons = len(report["screening"]["reasons"]) > 0
            is_not_no_further_tests = report["screening"]["result"] != "NO_FURTHER_TESTS_INDICATED"
            if has_reasons != is_not_no_further_tests:
                print("error: invariant violated: screening.reasons non-empty iff result != NO_FURTHER_TESTS_INDICATED", file=sys.stderr)
                return EXIT_INVARIANT_VIOLATION

        band_colors = {}
        config_dir = os.path.join(os.path.dirname(os.path.abspath(args.db_path)), "config")
        design_tokens_path = os.path.join(config_dir, "design_tokens.json")
        if os.path.exists(design_tokens_path):
            with open(design_tokens_path, "r", encoding="utf-8") as f:
                design_tokens = json.load(f)
            for key, value in design_tokens.get("colors", {}).items():
                if key.startswith("band-"):
                    band_colors[key] = value if isinstance(value, str) else value.get("fill")

        png_bytes = render_detection_map_png(report["detection_map"], band_colors)

        envelope = {
            "report": report,
            "detection_map_png_base64": base64.b64encode(png_bytes).decode("ascii"),
        }

        print(json.dumps(envelope))
        return EXIT_OK
    except Exception as exc:  # pragma: no cover - defensive
        print(f"error: unexpected error: {exc}", file=sys.stderr)
        return EXIT_UNEXPECTED_ERROR
    finally:
        conn.close()


if __name__ == "__main__":
    sys.exit(main())
