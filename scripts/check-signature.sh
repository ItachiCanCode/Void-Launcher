#!/usr/bin/env bash
# Fails unless the APK is signed with the permanent Void Launcher release key (not a debug or temporary key).
# Usage: scripts/check-signature.sh <apk>      (needs SIGNING_CERT_SHA256 in the environment)
set -eu
APK="$1"
APKSIGNER=$(ls "${ANDROID_HOME:-$ANDROID_SDK_ROOT}"/build-tools/*/apksigner | sort -V | tail -1)
OUT=$("$APKSIGNER" verify --print-certs "$APK")
echo "$OUT"
GOT=$(echo "$OUT" | grep -m1 "SHA-256 digest" | sed 's/.*: //' | tr -d ' :' | tr 'a-f' 'A-F')
WANT=$(echo "$SIGNING_CERT_SHA256" | tr -d ':')
if [ "$GOT" != "$WANT" ]; then
  echo "::error title=Wrong signing key::$APK is signed with $GOT, expected $WANT"
  exit 1
fi
echo "Signature OK: $APK is signed with the Void Launcher release key"
