# Shared by tools/ios-sim-check.sh and tools/ios-store-screens.sh (sourced; macOS with Xcode).
BUNDLE="com.vernuko.app"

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
  [ -z "${OUT:-}" ] || diagnose "$udid" "$OUT" "not-ready"
  return 1
}

# What explains a launch that went wrong, printed and kept next to the screenshots as $3-*: whether the app is still
# running, the app's own log (demo data only; the log holds no names), its lines in the system log and crash reports.
# Never fails the calling script.
diagnose() {
  local udid="$1" out="$2" label="$3" data f
  echo "--- diagnostics: $label"
  if xcrun simctl spawn "$udid" launchctl list 2>/dev/null | grep -q "$BUNDLE"; then
    echo "the app process is running"
  else
    echo "the app process is NOT running"
  fi
  data=$(xcrun simctl get_app_container "$udid" "$BUNDLE" data 2>/dev/null || true)
  if [ -n "$data" ]; then
    while IFS= read -r f; do
      echo "--- app log: ${f#"$data"/}"
      tail -n 60 "$f" || true
      cp "$f" "$out/$label-$(basename "$f")" 2>/dev/null || true
    done < <(find "$data/Library" -name "*.log" -mmin -30 2>/dev/null || true)
  fi
  xcrun simctl spawn "$udid" log show --style compact --last 3m --predicate 'process == "Vernuko"' > "$out/$label-syslog.txt" 2>&1 || true
  echo "--- system log (Vernuko), last lines"
  tail -n 60 "$out/$label-syslog.txt" || true
  find "$HOME/Library/Logs/DiagnosticReports" -mmin -30 -iname "*Vernuko*" -exec cp {} "$out/" \; 2>/dev/null || true
}

# Exit status 0 when the app area of a screenshot (below the status bar, above the home indicator) is a single
# colour: a frame the app has not drawn yet. The picture is shrunk to 32×64 with sips and read as BMP.
blank() {
  local dir status=1
  dir=$(mktemp -d)
  if sips -s format bmp -z 64 32 "$1" --out "$dir/small.bmp" > /dev/null 2>&1; then
    python3 "$(dirname "${BASH_SOURCE[0]}")/png-blank.py" "$dir/small.bmp" && status=0
  fi
  rm -rf "$dir"
  return $status
}

# Takes a screenshot; while the app area is blank, waits and takes it again (5 tries, 3 s apart).
shot() {
  local udid="$1" file="$2"
  for attempt in 1 2 3 4 5; do
    xcrun simctl io "$udid" screenshot "$file" > /dev/null
    if ! blank "$file"; then return 0; fi
    echo "blank frame, taking again: $(basename "$file") (try $attempt)"
    sleep 3
  done
  echo "::error::the app area stayed blank: $(basename "$file")"
  diagnose "$udid" "$(dirname "$file")" "$(basename "$file" .png)-blank"
  return 1
}
