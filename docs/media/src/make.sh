#!/usr/bin/env bash
# Rebuilds docs/media/*.png. The wheel is frosted glass, so compose.py first writes the background patch under
# each wheel, Spoke's offscreen renderer draws each wheel over its patch (--behind), then compose.py lays
# them out over the same backgrounds.
# Usage: bash docs/media/src/make.sh path/to/Spoke.exe [photo.jpg for the drop wheel]
set -e
here="$(cd "$(dirname "$0")" && pwd)"
exe="$1"; photo="${2:-$here/photo.jpg}"
out="$(mktemp -d)"
cd "$here"
python compose.py behind "$out"
r() { name="$1"; shift; "$exe" --render "$out/$name.png" --behind "$out/behind-$name.png" --transparent --scale 1.5 "$@"; }
r hero   --config demo.json   --theme Aurora --hover 2
r simple --config simple.json --theme Aurora --hover 1
r ring   --config demo.json   --theme Aurora --ring 4 --ring-hover 2
r drop   --config simple.json --theme Aurora --drop "$photo" --hover 2
for t in Aurora Ember Paper Graphite Onyx; do
  r "t-$t" --config simple.json --theme $t --hover 0
done
python compose.py "$out" "$here/.."
