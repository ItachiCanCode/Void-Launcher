#!/usr/bin/env bash
# Runs on a phone emulator: opens the phone setup app and saves a screenshot of each screen to phone-out/.
set -u
OUT=phone-out
PKG=io.github.itachicancode.voidlauncher.setup
APK=setup-android/app/build/outputs/apk/release/VoidLauncherSetup-release.apk
mkdir -p "$OUT"
shot() { adb exec-out screencap -p > "$OUT/phone-$1.png" 2>/dev/null || true; }
dump() { adb shell uiautomator dump --compressed /sdcard/ui.xml > /dev/null 2>&1; adb exec-out cat /sdcard/ui.xml > "$OUT/ui.xml" 2>/dev/null; }
tap() {  # tap the node whose text (or class) matches
  local xy
  xy=$(python3 - "$1" "$2" "$OUT/ui.xml" << 'PY'
import re, sys
import xml.etree.ElementTree as ET
kind, want, path = sys.argv[1], sys.argv[2], sys.argv[3]
for n in ET.parse(path).iter("node"):
    if (kind == "text" and n.get("text") == want) or (kind == "class" and n.get("class", "").endswith(want)):
        x1, y1, x2, y2 = map(int, re.match(r"\[(\d+),(\d+)\]\[(\d+),(\d+)\]", n.get("bounds")).groups())
        print((x1 + x2) // 2, (y1 + y2) // 2)
        break
PY
)
  [ -n "$xy" ] && adb shell input tap $xy
  sleep 2
}

adb install -r "$APK" || { echo "install failed"; exit 1; }
adb shell am start -n "$PKG/.MainActivity"; sleep 6
shot 1-ready
dump; tap text "Next"; sleep 12
shot 2-choose
dump; tap text "Enter the address yourself"
dump; tap class EditText
adb shell input keyevent KEYCODE_MOVE_END 67 67 67 67 67 67 67 67 67 67 67 67 67 67 67 67 67 67 67 67   # clear what the scan filled in
adb shell input text 192.168.1.50; sleep 1
adb shell input keyevent KEYCODE_BACK; sleep 1
shot 3-address
dump; tap text "Install on this TV"; sleep 9
shot 4-installing
echo "done"
