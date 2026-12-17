#!/bin/sh
# Builds the Windows Release player to Builds/Windows/CogniVision.exe (gitignored).
set -e
cd "$(dirname "$0")/.."
. tools/unity_env.sh
"$UNITY_EXE" -batchmode -nographics -quit -projectPath "$PROJECT_PATH" -executeMethod CogniVision.Editor.WindowsBuildScript.BuildWindows64 -logFile "$PROJECT_PATH\batchmode-build.log"
grep -i "result=Succeeded\|totalErrors\|totalWarnings" unity/CogniVision/batchmode-build.log | tail -5
