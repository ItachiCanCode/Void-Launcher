#!/usr/bin/env bash
# Runs a build command. If it fails, the key error lines are re-published as a GitHub annotation
# so the reason is visible without opening the raw log. Usage: scripts/ci-gradle.sh ./gradlew <tasks...>
set -o pipefail
LOG=$(mktemp)
"$@" 2>&1 | tee "$LOG"
code=${PIPESTATUS[0]}
if [ "$code" -ne 0 ]; then
  msg=$(grep -E "^e: |error:|FAILED|Exception|What went wrong|Execution failed|Unresolved|mismatch|Cannot|cannot" "$LOG" | head -30)
  [ -z "$msg" ] && msg=$(tail -25 "$LOG")
  msg="${msg//'%'/'%25'}"; msg="${msg//$'\r'/'%0D'}"; msg="${msg//$'\n'/'%0A'}"
  echo "::error title=Build failed::$msg"
fi
exit "$code"
