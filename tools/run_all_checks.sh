#!/bin/sh
# Runs every automated check a step report needs: EditMode, PlayMode, pytest,
# check_hardcoding.py, generate.py --check. Stops at the first failure (set -e).
set -e
cd "$(dirname "$0")/.."
echo "== EditMode =="
tools/run_editmode.sh
echo "== PlayMode =="
tools/run_playmode.sh
echo "== pytest =="
analysis/.venv/Scripts/python.exe -m pytest -q
echo "== check_hardcoding.py =="
python tools/check_hardcoding.py
echo "== generate.py --check =="
python tools/generate.py --check
