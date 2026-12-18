#!/usr/bin/env bash
# Runs inside a booted TV emulator: (1) the phone setup app's install logic over ADB-TCP, (2) the behavior test.
# The emulator's own adb port (5555) is tried first; if that fails, ADB-over-TCP is switched on and forwarded.
# Usage: scripts/emulator-checks.sh <api-level>
set -u
API="${1:-x}"
annotate() { local m="$2"; m="${m//'%'/'%25'}"; m="${m//$'\r'/'%0D'}"; m="${m//$'\n'/'%0A'}"; echo "::$1 title=API $API setup-app::$m"; }
trap 'rc=$?; [ $rc -ne 0 ] && echo "::error title=API $API script::exited with code $rc at line $LINENO, last command: $BASH_COMMAND"' EXIT
APK_ABS="$PWD/app/build/outputs/apk/debug/VoidLauncher-debug.apk"

# Newer Android versions ask the user to approve a new ADB key. A CI emulator can't click Allow, so pre-authorize
# a key through the emulator's root adb (works on userdebug images). Without root the test just times out.
KEYDIR=$(mktemp -d)
adb keygen "$KEYDIR/adbkey" > /dev/null 2>&1
if adb -s emulator-5554 root > /dev/null 2>&1; then
  adb wait-for-device; sleep 4
  adb -s emulator-5554 shell "cat >> /data/misc/adb/adb_keys" < "$KEYDIR/adbkey.pub"
  # adbd runs as the shell user after "unroot": the key file must be readable by it
  adb -s emulator-5554 shell "chown system:shell /data/misc/adb/adb_keys; chmod 640 /data/misc/adb/adb_keys; restorecon /data/misc/adb/adb_keys" > /dev/null 2>&1
  adb -s emulator-5554 unroot > /dev/null 2>&1
  adb wait-for-device; sleep 4
  annotate notice "pre-authorized the test ADB key through root"
else
  annotate warning "adb root not available on this image; the installer test may wait for an on-screen approval"
fi

installer_test() {  # port
  (cd setup-android && TV_ADB_HOST=127.0.0.1 TV_ADB_PORT="$1" TV_APK="$APK_ABS" TV_API="$API" TV_KEYDIR="$KEYDIR" \
    timeout 420 ./gradlew cleanTestDebugUnitTest testDebugUnitTest --offline --no-daemon --console=plain 2>&1)
}
key_lines() { grep -E "STEP|FAILED|Exception|Error|Caused|at dadb|InstallerTest|installer steps|PASSED" | head -30; }

FAILED=0
if LOG=$(installer_test 5555); then
  annotate notice "installer test PASS via the emulator's adb port 5555"
else
  A=$(echo "$LOG" | key_lines)
  adb -s emulator-5554 tcpip 5555 > /dev/null 2>&1
  adb wait-for-device; sleep 8
  adb -s emulator-5554 forward tcp:15555 tcp:5555
  if LOG=$(installer_test 15555); then
    annotate notice "installer test PASS via adb tcpip + forward (direct port 5555 failed: $A)"
  else
    annotate error "installer test failed both ways.
direct 5555:
$A
tcpip+forward:
$(echo "$LOG" | key_lines)"
    FAILED=1
  fi
fi
bash scripts/smoke-test.sh "$API" || exit 1
exit $FAILED
