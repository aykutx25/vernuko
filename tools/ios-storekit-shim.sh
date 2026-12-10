#!/usr/bin/env bash
# Compiles the StoreKit 2 bridge of the iPhone/iPad app (src/Vernuko.Mobile.iOS/StoreKit/VernukoStore.swift) into a
# static library for one .NET runtime identifier. Called by the iOS project's build (macOS with Xcode only).
# Usage: tools/ios-storekit-shim.sh <ios-arm64|iossimulator-arm64|iossimulator-x64> <output-folder> [minimum iOS version]
set -euo pipefail
RID="$1"
OUT="$2"
MIN="${3:-16.0}"
case "$RID" in
  ios-arm64) SDK=iphoneos; TARGET="arm64-apple-ios$MIN" ;;
  iossimulator-arm64) SDK=iphonesimulator; TARGET="arm64-apple-ios$MIN-simulator" ;;
  iossimulator-x64) SDK=iphonesimulator; TARGET="x86_64-apple-ios$MIN-simulator" ;;
  *) echo "ios-storekit-shim: unknown runtime identifier '$RID'" >&2; exit 2 ;;
esac
SRC="$(cd "$(dirname "$0")/.." && pwd)/src/Vernuko.Mobile.iOS/StoreKit/VernukoStore.swift"
mkdir -p "$OUT"
# Swift 5 language mode: the file is checked as written, whatever the default of the installed Xcode becomes.
xcrun --sdk "$SDK" swiftc -target "$TARGET" -swift-version 5 -O -whole-module-optimization -parse-as-library \
  -module-name VernukoStore -emit-library -static -o "$OUT/libVernukoStore.a" "$SRC"
echo "ios-storekit-shim: $OUT/libVernukoStore.a ($TARGET)"
