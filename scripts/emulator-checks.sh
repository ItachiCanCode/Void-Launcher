#!/usr/bin/env bash
# Runs inside a booted TV emulator. Usage: scripts/emulator-checks.sh <api-level> <suite>
#   suite "installer": the phone setup app's install code against the emulator (Android 9 emulator only: newer
#                      emulators accept just one ADB client and the library does not support older ones;
#                      real TVs accept network connections directly)
#   suite "smoke":     the launcher behavior test (scripts/smoke-test.sh)
set -u
API="${1:-x}"
SUITE="${2:-smoke}"
annotate() { local m="$2"; m="${m//'%'/'%25'}"; m="${m//$'\r'/'%0D'}"; m="${m//$'\n'/'%0A'}"; echo "::$1 title=API $API $SUITE::$m"; }
trap 'rc=$?; [ $rc -ne 0 ] && echo "::error title=API $API script::exited with code $rc at line $LINENO, last command: $BASH_COMMAND"' EXIT
APK_ABS="$PWD/app/build/outputs/apk/release/VoidLauncher-release.apk"

if [ "$SUITE" = "installer" ]; then
  if LOG=$(cd setup-android && TV_ADB_HOST=127.0.0.1 TV_ADB_PORT=5555 TV_APK="$APK_ABS" TV_API="$API" \
      timeout 420 ./gradlew cleanTestDebugUnitTest testDebugUnitTest --offline --no-daemon --console=plain 2>&1); then
    annotate notice "installer test PASS: the phone app's code installed the launcher on a TV emulator and checked the result"
    exit 0
  fi
  annotate error "installer test failed:
$(echo "$LOG" | grep -E "STEP|FAILED|Exception|Error|Caused|at dadb|InstallerTest|PASSED" | head -30)"
  exit 1
fi

bash scripts/smoke-test.sh "$API"
