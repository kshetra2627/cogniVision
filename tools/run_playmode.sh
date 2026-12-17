#!/bin/sh
# Runs the full PlayMode suite in Unity batch mode. Deliberately NO -nographics -- PlayMode
# renders real GPU frames; -nographics silently fakes pixel data (see docs/DECISIONS.md
# 2026-11-25).
set -e
cd "$(dirname "$0")/.."
. tools/unity_env.sh
"$UNITY_EXE" -batchmode -projectPath "$PROJECT_PATH" -runTests -testPlatform PlayMode -testResults "$PROJECT_PATH\test-results-playmode.xml" -logFile "$PROJECT_PATH\batchmode-playmode.log"
grep -o 'result="[A-Za-z]*" total="[0-9]*" passed="[0-9]*" failed="[0-9]*" inconclusive="[0-9]*" skipped="[0-9]*"' unity/CogniVision/test-results-playmode.xml | head -1
