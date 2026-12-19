#!/usr/bin/env bash
# Runs inside a booted TV emulator: (1) the phone setup app's install code against the emulator (Android 9 only,
# see below), (2) the launcher behavior test. Usage: scripts/emulator-checks.sh <api-level>
set -u
API="${1:-x}"
annotate() { local m="$2"; m="${m//'%'/'%25'}"; m="${m//$'\r'/'%0D'}"; m="${m//$'\n'/'%0A'}"; echo "::$1 title=API $API setup-app::$m"; }
trap 'rc=$?; [ $rc -ne 0 ] && echo "::error title=API $API script::exited with code $rc at line $LINENO, last command: $BASH_COMMAND"' EXIT
APK_ABS="$PWD/app/build/outputs/apk/debug/VoidLauncher-debug.apk"
key_lines() { grep -E "STEP|FAILED|Exception|Error|Caused|at dadb|InstallerTest|installer steps|PASSED" | head -30; }

FAILED=0
if [ "$API" = "28" ]; then
  # The phone app talks ADB directly to the TV. That works against the Android 9 TV emulator's own ADB port.
  # Newer emulators accept only one ADB client (the connection just hangs) and the library does not support
  # older ones, so those levels are not run. Real TVs accept network connections directly.
  if LOG=$(cd setup-android && TV_ADB_HOST=127.0.0.1 TV_ADB_PORT=5555 TV_APK="$APK_ABS" TV_API="$API" \
      timeout 420 ./gradlew cleanTestDebugUnitTest testDebugUnitTest --offline --no-daemon --console=plain 2>&1); then
    annotate notice "installer test PASS: the phone app's code installed the launcher on a TV emulator and checked the result"
  else
    annotate error "installer test failed:
$(echo "$LOG" | key_lines)"
    FAILED=1
  fi
else
  annotate notice "installer test not run on API $API (verified on the Android 9 TV emulator only; see scripts/emulator-checks.sh)"
fi
bash scripts/smoke-test.sh "$API" || exit 1
exit $FAILED
