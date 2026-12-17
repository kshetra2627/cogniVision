#!/bin/sh
# Runs the full EditMode suite in Unity batch mode. See docs/step_reports/step_00.md for
# the original hand-typed form of this command.
set -e
cd "$(dirname "$0")/.."
. tools/unity_env.sh
"$UNITY_EXE" -batchmode -nographics -projectPath "$PROJECT_PATH" -runTests -testPlatform EditMode -testResults "$PROJECT_PATH\test-results-editmode.xml" -logFile "$PROJECT_PATH\batchmode-editmode.log"
grep -o 'result="[A-Za-z]*" total="[0-9]*" passed="[0-9]*" failed="[0-9]*" inconclusive="[0-9]*" skipped="[0-9]*"' unity/CogniVision/test-results-editmode.xml | head -1
