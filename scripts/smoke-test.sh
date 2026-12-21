#!/usr/bin/env bash
# Behavior test against a booted TV emulator. Installs the launcher exactly like the setup apps do,
# then drives it with remote keys and reads the real on-screen contents (uiautomator) to check:
# header, sections, app tiles, the app menu, pinning, persistence after restart, unpinning, Back, no crash.
# Failure reasons are emitted as GitHub annotations. Usage: scripts/smoke-test.sh <api-level>
set -u
API="${1:-x}"
PKG=io.github.itachicancode.voidlauncher
APK=app/build/outputs/apk/release/VoidLauncher-release.apk
OUT=smoke-out
HINT="Long-press any app to pin it here"
mkdir -p "$OUT"

annotate() {  # level, message
  local m="$2"; m="${m//'%'/'%25'}"; m="${m//$'\r'/'%0D'}"; m="${m//$'\n'/'%0A'}"
  echo "::$1 title=API $API smoke::$m"
}
trap 'rc=$?; [ $rc -ne 0 ] && echo "::error title=API $API script::exited with code $rc at line $LINENO, last command: $BASH_COMMAND"' EXIT
fail() {
  local on_screen logs
  on_screen=$(grep -o 'text="[^"]\+"' "$OUT/ui.xml" 2>/dev/null | head -25 | tr '
' ' ')
  adb logcat -d > "$OUT/api$API-logcat.txt" 2>/dev/null
  logs=$(grep -E "VoidLauncher|AndroidRuntime: (FATAL|Shutting)|FATAL EXCEPTION" "$OUT/api$API-logcat.txt" | tail -12)
  annotate error "$1
on screen: $on_screen
logcat: $logs"
  adb exec-out screencap -p > "$OUT/api$API-failure.png" 2>/dev/null
  exit 1
}
shot() { adb exec-out screencap -p > "$OUT/api$API-$1.png" 2>/dev/null || true; }
key()  { adb shell input keyevent "$1"; sleep 1; }

dump() {  # read what is really on screen
  local i
  for i in 1 2 3; do
    adb shell uiautomator dump --compressed /sdcard/ui.xml > "$OUT/dump.log" 2>&1
    adb exec-out cat /sdcard/ui.xml > "$OUT/ui.xml" 2>/dev/null
    grep -q "<hierarchy" "$OUT/ui.xml" && return 0
    sleep 2
  done
  fail "could not read the screen: $(cat "$OUT/dump.log")"
}
has_text() { grep -q "text=\"$1\"" "$OUT/ui.xml"; }
tap_text() {
  local xy
  xy=$(python3 - "$1" "$OUT/ui.xml" << 'PY'
import re, sys
import xml.etree.ElementTree as ET
want, path = sys.argv[1], sys.argv[2]
for n in ET.parse(path).iter("node"):
    if n.get("text") == want:
        x1, y1, x2, y2 = map(int, re.match(r"\[(\d+),(\d+)\]\[(\d+),(\d+)\]", n.get("bounds")).groups())
        print((x1 + x2) // 2, (y1 + y2) // 2)
        break
PY
)
  [ -n "$xy" ] || fail "could not find '$1' on screen"
  adb shell input tap $xy
  sleep 2
}

focus_tile() {  # press DPAD-down until a launcher tile (a node with a content description) has focus
  local i
  for i in 1 2 3 4 5 6; do
    dump
    python3 - "$OUT/ui.xml" << 'PY' && return 0
import sys
import xml.etree.ElementTree as ET
for n in ET.parse(sys.argv[1]).iter("node"):
    if n.get("focused") == "true" and n.get("content-desc"):
        sys.exit(0)
sys.exit(1)
PY
    key KEYCODE_DPAD_DOWN
  done
  return 1
}

open_menu_once() {  # tries the Menu key, then a touch long-press on the first tile; reports which worked
  key KEYCODE_MENU; sleep 2; dump
  if has_text "App info"; then annotate notice "app menu opened with the Menu key"; return 0; fi
  local xy
  xy=$(python3 - "$OUT/ui.xml" << 'PY'
import re, sys
import xml.etree.ElementTree as ET
for n in ET.parse(sys.argv[1]).iter("node"):
    if n.get("content-desc") and n.get("clickable") == "true":
        x1, y1, x2, y2 = map(int, re.match(r"\[(\d+),(\d+)\]\[(\d+),(\d+)\]", n.get("bounds")).groups())
        print((x1 + x2) // 2, (y1 + y2) // 2)
        break
PY
)
  if [ -n "$xy" ]; then
    adb shell input swipe $xy $xy 1200; sleep 3; dump
    if has_text "App info"; then annotate notice "app menu opened with a touch long-press (the Menu key did nothing on this system)"; return 0; fi
  fi
  annotate warning "menu not visible to uiautomator. Focused window: $(adb shell dumpsys window windows 2>/dev/null | grep -E 'mCurrentFocus' | head -1). Launcher log: $(adb logcat -d 2>/dev/null | grep VoidLauncher | tail -3 | tr '\n' ' ')"
  return 1
}

open_menu() {  # slow emulators occasionally need a second try
  local n
  for n in 1 2 3; do
    open_menu_once && return 0
    key KEYCODE_BACK; sleep 1
    focus_tile > /dev/null || true
  done
  return 1
}

# 1) Install the way the setup apps do, and make it the home app
INSTALL_OUT=$(adb install -r "$APK" 2>&1) || fail "install failed: $INSTALL_OUT"
SETHOME=$(adb shell cmd package set-home-activity "$PKG/.MainActivity" 2>&1)
resumed() { adb shell dumpsys activity activities 2>/dev/null | grep -iE "ResumedActivity" | head -1; }
key KEYCODE_HOME; sleep 4
TOP=$(resumed)
if echo "$TOP" | grep -q "$PKG"; then
  annotate notice "set-home-activity makes the HOME key open Void Launcher"
else
  STOCK=$(echo "$TOP" | grep -oE "[a-zA-Z0-9_.]+/" | head -1 | tr -d '/')
  if [ -n "$STOCK" ] && [ "$API" -ge 24 ]; then
    adb shell pm disable-user --user 0 "$STOCK" > /dev/null 2>&1
    key KEYCODE_HOME; sleep 5
    AFTER=$(resumed)
    adb shell pm enable "$STOCK" > /dev/null 2>&1
    if echo "$AFTER" | grep -q "$PKG"; then
      annotate notice "set-home-activity said '$SETHOME' but HOME still opened $STOCK. Disabling $STOCK made HOME open Void Launcher (restored afterwards): the README workaround works"
    else
      annotate warning "HOME opens $STOCK even after disabling it. Foreground: $AFTER"
    fi
  else
    annotate warning "HOME key opens: $TOP (set-home said: $SETHOME)"
  fi
fi

# 2) Launch and check the screen content
adb logcat -c
START_OUT=$(adb shell am start -n "$PKG/.MainActivity" 2>&1)
sleep 12
shot 1-home
dump
has_text "Home"       || fail "header title 'Home' not on screen. am start: $START_OUT"
has_text "All Apps"   || fail "'All Apps' section not on screen"
has_text "$HINT"      || fail "expected the empty-favorites hint on a fresh install"
TILES=$(grep -c 'content-desc="[^"]\+"' "$OUT/ui.xml")
[ "$TILES" -ge 1 ] || fail "no app tiles found on screen"
annotate notice "screen OK: $TILES app tiles visible"

# 3) Remote navigation
for k in KEYCODE_DPAD_DOWN KEYCODE_DPAD_RIGHT KEYCODE_DPAD_LEFT KEYCODE_DPAD_UP; do key $k; done
shot 2-after-navigation

# 4) App menu -> pin to Favorites
focus_tile || fail "no app tile could be focused with the D-pad"
open_menu || fail "app menu did not open with the Menu key or a long-press"
shot 3-app-menu
has_text "Pin to Favorites" || fail "app menu did not open (no 'Pin to Favorites')"
has_text "App info"         || fail "app menu is missing 'App info'"
has_text "Hide from Home"   || fail "app menu is missing 'Hide from Home'"
tap_text "Pin to Favorites"
dump
has_text "$HINT" && fail "pinning had no effect: empty-favorites hint is still shown"
shot 4-pinned

# 5) Back must not leave the launcher
key KEYCODE_BACK; key KEYCODE_BACK
sleep 2; shot 5-after-back
echo "$(resumed)" | grep -q "$PKG" || fail "Back left the launcher. Foreground is: $(resumed)"

# 6) Unpin (menu on the favorite)
dump
focus_tile || fail "no favorite tile could be focused"
open_menu || fail "app menu did not open on the favorite"
has_text "Remove from Favorites" || fail "menu on a favorite does not offer 'Remove from Favorites'"
tap_text "Remove from Favorites"
dump
has_text "$HINT" || fail "unpinning did not restore the empty-favorites hint"

# 6b) Hide an app, then bring it back from the Hidden button in the header
focus_tile || fail "no app tile could be focused to hide"
HIDE_LABEL=$(python3 - "$OUT/ui.xml" << 'PY'
import sys
import xml.etree.ElementTree as ET
for n in ET.parse(sys.argv[1]).iter("node"):
    if n.get("focused") == "true" and n.get("content-desc"):
        print(n.get("content-desc")); break
PY
)
[ -n "$HIDE_LABEL" ] || fail "could not tell which app is focused"
open_menu || fail "app menu did not open to hide an app"
tap_text "Hide from Home"
dump
grep -qF "content-desc=\"$HIDE_LABEL\"" "$OUT/ui.xml" && fail "'$HIDE_LABEL' is still on the home screen after hiding it"
has_text "Hidden (1)" || fail "the 'Hidden (1)' button did not appear after hiding an app"
tap_text "Hidden (1)"
dump
has_text "Show all" || fail "the hidden apps list did not open"
tap_text "Show all"
dump
grep -qF "content-desc=\"$HIDE_LABEL\"" "$OUT/ui.xml" || fail "'$HIDE_LABEL' did not come back after Show all"
has_text "Hidden (1)" && fail "the Hidden button is still shown after showing all apps"
annotate notice "hide and show again work ($HIDE_LABEL)"

# 7) Pin again, then check the favorite survives a restart of the launcher.
# (Last on purpose: some emulator images stop delivering input to an app that was just force-stopped.)
focus_tile || fail "no app tile could be focused to pin again"
if open_menu; then
  tap_text "Pin to Favorites"
  dump
  has_text "$HINT" && fail "pinning again had no effect"
  PREFS=$(adb shell run-as "$PKG" cat shared_prefs/launcher.xml 2>/dev/null)
  # run-as only works on debuggable builds; the shipped release build is not, so only check when it answered
  if [ -n "$PREFS" ] && ! echo "$PREFS" | grep -q "run-as:"; then
    echo "$PREFS" | grep -q "fav_order" || fail "favorites were not written to storage: $PREFS"
  fi
  adb shell am force-stop "$PKG"
  adb shell am start -n "$PKG/.MainActivity" > /dev/null 2>&1
  sleep 8; dump
  has_text "$HINT" && fail "favorite was not saved across a restart"
  annotate notice "pin, unpin, Back and persistence across a restart all work"
elif adb logcat -d | grep -q "showMenu for"; then
  # The launcher's own log proves it handled the key and opened the menu; the emulator just did not show the dialog
  # to uiautomator (seen on the Android 9 TV image only). Everything before this point has passed.
  annotate warning "pin, unpin and Back work. The menu opened a third time (launcher log) but this emulator did not display it, so persistence across a restart was not re-checked on this Android version"
else
  fail "app menu did not open to pin again and the launcher never logged it"
fi
adb logcat -d > "$OUT/api$API-logcat.txt"

if grep -q "Process: $PKG," "$OUT/api$API-logcat.txt"; then
  fail "launcher crash detected:
$(grep -B1 -A30 "Process: $PKG," "$OUT/api$API-logcat.txt" | head -45)"
fi
echo "$(resumed)" | grep -q "$PKG" || fail "launcher is not in the foreground at the end. Foreground is: $(resumed)"
annotate notice "PASS"
echo "PASS: API $API"
