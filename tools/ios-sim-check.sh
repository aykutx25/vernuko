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

# Launches the app with the given arguments (a demo with --auto-login) and waits until it reports the signed-in page
# open (Documents/vernuko-ready.txt, written by AppDelegate), at most 3 minutes. The first launch of each demo creates
# its database and takes noticeably longer than later ones.
launch_ready() {
  local udid="$1"; shift
  local data
  data=$(xcrun simctl get_app_container "$udid" "$BUNDLE" data 2>/dev/null || true)
  [ -z "$data" ] || rm -f "$data/Documents/vernuko-ready.txt"
  xcrun simctl launch "$udid" "$BUNDLE" "$@" > /dev/null
  data=$(xcrun simctl get_app_container "$udid" "$BUNDLE" data)
  for _ in $(seq 1 90); do
    if [ -f "$data/Documents/vernuko-ready.txt" ]; then sleep 3; return 0; fi
    sleep 2
  done
  echo "::error::the app did not open the page within 3 minutes: $*"
  return 1
}

run_device() {
  local udid="$1" name="$2"
  echo "== $name ($udid)"
  xcrun simctl boot "$udid" 2>/dev/null || true
  xcrun simctl bootstatus "$udid" -b
  xcrun simctl install "$udid" "$APP"

  # 1. Self-check, then the Randevu demo login screen. The app's console goes to a file (diagnostics on failure).
  local marker="$OUT/.$name-start"
  touch "$marker"
  xcrun simctl launch --console-pty "$udid" "$BUNDLE" --self-check --demo > "$OUT/$name-console.txt" 2>&1 &
  local console_pid=$!
  local data report=""
  sleep 3
  data=$(xcrun simctl get_app_container "$udid" "$BUNDLE" data)
  for _ in $(seq 1 90); do
    if [ -f "$data/Documents/vernuko-self-check.json" ]; then report="$data/Documents/vernuko-self-check.json"; break; fi
    sleep 2
  done
  if [ -z "$report" ]; then
    echo "::error::$name: self-check report not written"
    xcrun simctl io "$udid" screenshot "$OUT/$name-no-report.png" || true
    kill "$console_pid" 2>/dev/null || true
    echo "--- app console"; tail -n 80 "$OUT/$name-console.txt" || true
    xcrun simctl spawn "$udid" log show --style compact --last 5m --predicate 'process == "Vernuko"' > "$OUT/$name-syslog.txt" 2>&1 || true
    echo "--- system log (Vernuko)"; tail -n 60 "$OUT/$name-syslog.txt" || true
    find "$HOME/Library/Logs/DiagnosticReports" -newer "$marker" -iname "*Vernuko*" -exec cp {} "$OUT/" \; 2>/dev/null || true
    ls "$OUT"
    return 1
  fi
  # Login screen while the app is still attached to the console (ending the console process ends the app).
  sleep 4
  xcrun simctl io "$udid" screenshot "$OUT/$name-randevu-giris.png"
  kill "$console_pid" 2>/dev/null || true
  cp "$report" "$OUT/$name-self-check.json"
  cat "$report"
  xcrun simctl terminate "$udid" "$BUNDLE" || true
  if ! python3 -c 'import json,sys; sys.exit(0 if json.load(open(sys.argv[1]))["Ok"] else 1)' "$report"; then
    echo "::error::$name: self-check failed"; return 1
  fi

  # 2. Each program signed in on its pages.
  for spec in "randevu --demo appointments" "randevu --demo customers" "stok --demo-stok sales" "stok --demo-stok inventory" \
              "servis --demo-servis servicetickets" "servis --demo-servis settings"; do
    set -- $spec
    if ! launch_ready "$udid" "$2" --auto-login "--page=$3"; then
      xcrun simctl io "$udid" screenshot "$OUT/$name-$1-$3-not-ready.png" || true
      xcrun simctl terminate "$udid" "$BUNDLE" || true
      return 1
    fi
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
