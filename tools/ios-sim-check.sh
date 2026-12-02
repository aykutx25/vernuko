#!/usr/bin/env bash
# Runs the iPhone/iPad app on iOS simulators (CI "ios" job; also works on a Mac with Xcode):
#   1. --self-check: database, Keychain, encryption, backup to Files and restore → Documents/vernuko-self-check.json
#   2. the three demos signed in on their main pages → screenshots
# Usage: tools/ios-sim-check.sh path/to/Vernuko.app output-folder
set -euo pipefail
APP="$1"
OUT="$2"
BUNDLE="com.vernuko.app"
mkdir -p "$OUT"

pick() {
  # Newest available iOS simulator whose name starts with $1 (e.g. "iPhone 1", "iPad Air").
  xcrun simctl list devices available -j | python3 -c '
import json, sys
prefix = sys.argv[1]
devices = json.load(sys.stdin)["devices"]
found = [d for runtime, items in sorted(devices.items()) if ".iOS-" in runtime for d in items if d["name"].startswith(prefix)]
print(found[-1]["udid"] if found else "")' "$1"
}

run_device() {
  local udid="$1" name="$2"
  echo "== $name ($udid)"
  xcrun simctl boot "$udid" 2>/dev/null || true
  xcrun simctl bootstatus "$udid" -b
  xcrun simctl install "$udid" "$APP"

  # 1. Self-check, then the Randevu demo login screen.
  xcrun simctl launch "$udid" "$BUNDLE" --self-check --demo
  local data report=""
  data=$(xcrun simctl get_app_container "$udid" "$BUNDLE" data)
  for _ in $(seq 1 90); do
    if [ -f "$data/Documents/vernuko-self-check.json" ]; then report="$data/Documents/vernuko-self-check.json"; break; fi
    sleep 2
  done
  if [ -z "$report" ]; then echo "::error::$name: self-check report not written"; return 1; fi
  cp "$report" "$OUT/$name-self-check.json"
  cat "$report"
  sleep 4
  xcrun simctl io "$udid" screenshot "$OUT/$name-randevu-giris.png"
  xcrun simctl terminate "$udid" "$BUNDLE" || true
  if ! python3 -c 'import json,sys; sys.exit(0 if json.load(open(sys.argv[1]))["Ok"] else 1)' "$report"; then
    echo "::error::$name: self-check failed"; return 1
  fi

  # 2. Each program signed in on its pages.
  for spec in "randevu --demo appointments" "randevu --demo customers" "stok --demo-stok sales" "stok --demo-stok inventory" \
              "servis --demo-servis servicetickets" "servis --demo-servis settings"; do
    set -- $spec
    xcrun simctl launch "$udid" "$BUNDLE" "$2" --auto-login "--page=$3"
    sleep 12
    xcrun simctl io "$udid" screenshot "$OUT/$name-$1-$3.png"
    xcrun simctl terminate "$udid" "$BUNDLE" || true
  done
  xcrun simctl shutdown "$udid" || true
}

xcrun simctl list devices available | grep -E "iPhone|iPad" || true
IPHONE=$(pick "iPhone 1")
IPAD=$(pick "iPad Air")
[ -n "$IPAD" ] || IPAD=$(pick "iPad")
[ -n "$IPHONE" ] || { echo "::error::no iPhone simulator"; exit 1; }
[ -n "$IPAD" ] || { echo "::error::no iPad simulator"; exit 1; }
status=0
run_device "$IPHONE" iphone || status=1
run_device "$IPAD" ipad || status=1
exit $status
