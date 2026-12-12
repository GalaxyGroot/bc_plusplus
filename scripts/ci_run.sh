#!/usr/bin/env bash
# Usage: ci_run.sh <script> [args...]
# Runs a script, and if it fails re-prints the tail of its output as a
# GitHub "::error::" annotation (annotations are readable without logging in).
log=$(mktemp)
if bash "$@" >"$log" 2>&1; then
  cat "$log"
else
  rc=$?
  cat "$log"
  msg=$(tail -c 1800 "$log" | python3 -c "import sys;print(sys.stdin.read().replace('%','%25').replace('\r','').replace('\n','%0A'))")
  echo "::error title=$1 failed (exit $rc)::$msg"
  exit "$rc"
fi
