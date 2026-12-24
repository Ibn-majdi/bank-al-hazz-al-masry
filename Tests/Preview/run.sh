#!/bin/sh
# Tests/Preview/run.sh <out-dir> [render]
# Plays four whole matches on the real game code; "render" also draws the pictures.
set -e
cd "$(dirname "$0")/../.."; OUT=$1; mkdir -p "$OUT"
python3 - "$OUT" <<'P'
import json, sys
from fontTools.ttLib import TTFont
out = {}
for n in ('Cairo-SemiBold', 'Cairo-ExtraBold'):
    f = TTFont(f'Assets/Resources/Fonts/{n}.ttf')
    out[n] = {str(c): f['hmtx'][g][0] / f['head'].unitsPerEm for c, g in f.getBestCmap().items() if c < 65536}
json.dump(out, open(sys.argv[1] + '/advance.json', 'w'))
P
dotnet build Tests/Preview -o "$OUT/bin" -v q
PIDS=""
play() { dotnet "$OUT/bin/Preview.dll" "$PWD" "$OUT" "$@" & PIDS="$PIDS $!"; }
play 1 1920x1080 ar 1 40 15
play 2 2340x1080 en 3 28 15
play 3 2400x1080 ar 3 40 60
play 4 1920x1440 ar 2 32 30
# phones playing together: a normal match, a lost phone, a host who leaves, one who comes back, a bad connection
for s in idle build two rejoin hostleaves hostrejoin badnet training training1 training2 training3; do play 5 2340x1080 ar 1 40 15 $s; done
for p in $PIDS; do wait $p; done
if [ "$2" = render ]; then
  PIDS=""
  for f in "$OUT"/shots-*.json; do node Tests/Preview/render.js "$OUT" "$(basename "$f")" & PIDS="$PIDS $!"; done
  for p in $PIDS; do wait $p; done
fi
