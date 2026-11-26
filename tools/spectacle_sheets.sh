#!/usr/bin/env bash
# The T64 stills for Bruno's phone (no GIFs): for each moment of the spectacle bots, one tall JPG, NOW on top, NEW under it,
# each labelled, from the same game camera. Optional crop: a zoomed copy of a part of both frames (x:y:w:h in 1920x1080).
# Usage: tools/spectacle_sheets.sh <shots-dir> <out-dir> <moment> "<label>" [crop]
set -euo pipefail
shots="$1"; out="$2"; moment="$3"; label="$4"; crop="${5:-}"
mkdir -p "$out"
now="$shots/now_$moment.png"; new="$shots/new_$moment.png"
[ -f "$now" ] && [ -f "$new" ] || { echo "missing: $moment"; exit 1; }
font="/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
[ -f "$font" ] || font="$(fc-match -f '%{file}' 'DejaVu Sans:bold' 2>/dev/null || true)"
tag() {  # tag <text> <colour>
  echo "drawbox=x=0:y=0:w=iw:h=64:color=black@0.72:t=fill,drawtext=fontfile=$font:text='$1':x=24:y=14:fontsize=36:fontcolor=$2"
}
src="scale=1280:720"
[ -n "$crop" ] && src="crop=$crop,scale=1280:-2"
ffmpeg -v error -y -i "$now" -i "$new" -filter_complex \
  "[0]$src,$(tag "NOW  $label" white)[a];[1]$src,$(tag "NEW  $label" 0xffc060)[b];[a][b]vstack=2" \
  -q:v 3 "$out/${moment}${crop:+_zoom}_now_new.jpg"
echo "$out/${moment}${crop:+_zoom}_now_new.jpg"
