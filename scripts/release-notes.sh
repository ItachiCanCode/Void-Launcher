#!/usr/bin/env bash
# Writes the GitHub release page text for a tag. Usage: scripts/release-notes.sh v1.1.0 <signing cert sha256>
set -eu
TAG="$1"; CERT="$2"; VER="${TAG#v}"
cat << EOF
## Install

| I have | Download | Then |
|---|---|---|
| An Android phone or tablet | **VoidLauncherSetup-Android.apk** | Open it and follow the three screens |
| A Windows PC | **VoidLauncherSetup.exe** | Run it and follow the three screens |
| Neither | **VoidLauncher.apk** | Install it on the TV with adb or a USB stick |

Before either setup app can work, turn on **USB debugging** on your TV once (the apps show you how). Full guide: https://github.com/ItachiCanCode/Void-Launcher#install-on-your-tv

## What is new in $VER

EOF
awk -v ver="$VER" 'index($0, "## " ver " ") == 1 {f=1; next} /^## / {f=0} f' CHANGELOG.md
cat << EOF

## Check your download

The Android apps are signed with the Void Launcher release key. Its SHA-256 certificate fingerprint is

\`$CERT\`

Every file's SHA-256 is listed in **SHA256SUMS.txt**, and the setup apps check the launcher's checksum before they install it. More in [SECURITY.md](https://github.com/ItachiCanCode/Void-Launcher/blob/main/SECURITY.md).

Android or Windows may show an "unknown developer" notice, because these apps are installed outside an app store. See "Security and Play Protect" in the README.
EOF
