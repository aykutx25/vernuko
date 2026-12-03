#!/usr/bin/env bash
# App Store screenshots of the iPhone/iPad app, at the sizes App Store Connect asks for:
#   iPhone 6.9" (1320×2868, 1290×2796 or 1260×2736) and iPad 13" (2064×2752 or 2048×2732), portrait.
# The three demos signed in on their main pages; light appearance; status bar 9:41, full battery and signal.
# Run by the "App Store screenshots" workflow; also works on a Mac with Xcode.
# Usage: tools/ios-store-screens.sh path/to/Vernuko.app output-folder
set -euo pipefail
APP="$1"
OUT="$2"
BUNDLE="com.vernuko.app"
mkdir -p "$OUT"

# Store order: what a buyer sees first.
SHOTS=(
  "randevu --demo appointments"
  "randevu --demo customers"
  "stok --demo-stok inventory"
  "servis --demo-servis servicetickets"
  "randevu --demo home"
  "randevu --demo settings"
)

pick() {
  # Newest available iOS simulator whose name matches the regular expression $1.
  xcrun simctl list devices available -j | python3 -c '
import json, re, sys
pattern = re.compile(sys.argv[1])
devices = json.load(sys.stdin)["devices"]
found = [d for runtime, items in sorted(devices.items()) if ".iOS-" in runtime for d in items if pattern.search(d["name"])]
print(found[-1]["udid"] if found else "")' "$1"
}

# Same as tools/ios-sim-check.sh: launch, then wait for Documents/vernuko-ready.txt (at most 3 minutes).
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

shoot_device() {
  local udid="$1" name="$2"
  echo "== $name ($udid)"
  xcrun simctl boot "$udid" 2>/dev/null || true
  xcrun simctl bootstatus "$udid" -b
  local booted=$SECONDS
  xcrun simctl ui "$udid" appearance light || true
  xcrun simctl status_bar "$udid" override --time "9:41" --batteryState charged --batteryLevel 100 --wifiMode active --wifiBars 3
  # Wi-Fi-only iPads have no cellular bars.
  xcrun simctl status_bar "$udid" override --cellularMode active --cellularBars 4 --operatorName "" 2>/dev/null || true
  xcrun simctl install "$udid" "$APP"

  # Warm-up: the first launch of each demo creates its database. A freshly booted simulator also shows one-off
  # system notifications in its first minutes; the shots start after those have come and gone.
  for demo in --demo --demo-stok --demo-servis; do
    launch_ready "$udid" "$demo" --auto-login --page=settings
    xcrun simctl terminate "$udid" "$BUNDLE" || true
  done
  while [ $((SECONDS - booted)) -lt 180 ]; do sleep 5; done

  local n=1
  for spec in "${SHOTS[@]}"; do
    set -- $spec
    launch_ready "$udid" "$2" --auto-login "--page=$3"
    xcrun simctl io "$udid" screenshot "$OUT/$name-$(printf %02d "$n")-$1-$3.png"
    xcrun simctl terminate "$udid" "$BUNDLE" || true
    n=$((n + 1))
  done
  xcrun simctl status_bar "$udid" clear || true
  xcrun simctl shutdown "$udid" || true
}

xcrun simctl list devices available | grep -E "iPhone|iPad" || true
IPHONE=$(pick '^iPhone [0-9]+ Pro Max$')
IPAD=$(pick '^iPad Pro 13')
[ -n "$IPHONE" ] || { echo "::error::no iPhone Pro Max (6.9 inch) simulator"; exit 1; }
[ -n "$IPAD" ] || { echo "::error::no iPad Pro 13-inch simulator"; exit 1; }
shoot_device "$IPHONE" iphone-6.9
shoot_device "$IPAD" ipad-13

# Every file must have a size App Store Connect accepts.
python3 - "$OUT" <<'PY'
import glob, os, struct, sys
accepted = {
    "iphone-6.9": {(1320, 2868), (1290, 2796), (1260, 2736)},
    "ipad-13": {(2064, 2752), (2048, 2732)},
}
bad = 0
files = sorted(glob.glob(os.path.join(sys.argv[1], "*.png")))
for path in files:
    with open(path, "rb") as f:
        width, height = struct.unpack(">II", f.read(24)[16:24])
    device = os.path.basename(path).split("-0")[0]
    ok = (width, height) in accepted.get(device, set())
    bad += not ok
    print(f"{'ok ' if ok else 'BAD'} {width}x{height} {os.path.basename(path)}")
if bad or not files:
    print("::error::screenshots missing or not at an App Store size")
    sys.exit(1)
PY
