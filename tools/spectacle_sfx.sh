#!/usr/bin/env bash
# The heavy gun reports of the combat spectacle (T64, Bruno 2026-11-25, item 2.1: "since the weapons are powerful, it makes
# sense for the sfx to be powerful as well"; then: "make the gunshots even louder; also it's too bassy at the start, so it's
# just a weird sound effect that reads more like an error than anything else"). The vendor fire clips are 97 % energy under
# 120 Hz (a 46 Hz tone at the attack). No paid call: each fire clip of Audio/Weapons (and its T50 hall copy) is rebuilt into
# ONE clip (one event, one sound, Bruno 2025-10-25), four layers, the attack in the mids:
#   1. the crack: a 45 ms white-noise burst, 1 to 6 kHz, hard-clipped, plus the vendor clip above 1 kHz (its own crack);
#   2. the body: the vendor clip high-passed at 100 Hz (no hum at the attack), +8 dB at 1.8 kHz, compressed;
#   3. the blast: pink noise 180 Hz to 3.5 kHz that decays over 0.5 s (the muzzle blast in the room);
#   4. the thump: brown noise 55 to 200 Hz, 15 ms after the crack, 80 ms long, not a tone.
# The sum goes into a gentle soft clip and is limited at -3 dBFS (Bruno: "make all shots a tad lower, they are clipping"). A room clip gets a short room echo, a hall clip keeps its own
# tail. A launcher or a rocket: less crack, a darker and longer blast, more thump (it is a whump, not a crack).
# Output: Assets/_Game/Resources/Spectacle/Heavy/<clip>.wav and Heavy/Hall/<clip>.wav (SpectacleFx.Heavy loads them by name).
# Run: tools/spectacle_sfx.sh [report-folder]   (a report folder gets the levels, the band shares and the sheets)
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SRC="$ROOT/Assets/_Game/Audio/Weapons"
OUT="$ROOT/Assets/_Game/Resources/Spectacle/Heavy"
REPORT="${1:-}"
mkdir -p "$OUT/Hall"
# The rocket and the grenade launcher are out (Bruno, 2026-11-25: "the rocket and laucher are still bad. at this point, i
# think we should look for stock sounds or use the invector ones instead"): they play their pre-T64 clips (no heavy copy).
CLIPS="pistol_shot_1 pistol_shot_2 rifle_shot_1 rifle_shot_2"

make() {  # make <in> <out> <hall:0|1> <kind: gun|launcher>
  local in="$1" out="$2" hall="$3" kind="$4" tail crack=1.8 blastlp=3500 blastlen=0.5 thump=30 thumplen=0.05 drive=3.5 cut=anull
  if [ "$hall" = 1 ]; then tail="anull"; else tail="aecho=0.8:0.5:38|95|170|280:0.4|0.28|0.18|0.1"; fi
  # A launcher or a rocket: the vendor clip carries the motor whine (1.1 to 1.5 kHz) from 0.6 s on (Bruno: "rocket shot has a
  # scream after it"): only its first 0.5 s is kept, faded out by 0.7 s; the room gives the tail (a hall: a longer echo).
  if [ "$kind" = launcher ]; then crack=1.2; blastlp=2200; blastlen=0.8; thump=45; thumplen=0.06; drive=3; cut="atrim=0:0.7,afade=t=out:st=0.5:d=0.2"
    [ "$hall" = 1 ] && tail="aecho=0.8:0.6:60|150|300|520:0.45|0.32|0.22|0.14"; fi
  ffmpeg -v error -y -i "$in" -f lavfi -i "anoisesrc=d=0.06:c=white:a=1:s=44100" -f lavfi -i "anoisesrc=d=0.2:c=brown:a=1:s=44100" \
    -f lavfi -i "anoisesrc=d=1:c=pink:a=1:s=44100" -filter_complex "\
[0:a]aformat=sample_rates=44100:channel_layouts=mono,asplit=2[a][b];\
[1:a]aformat=channel_layouts=mono,highpass=f=1000,highpass=f=1000,lowpass=f=6000,afade=t=out:st=0.004:d=0.04,volume=$crack,asoftclip=type=tanh[crackA];\
[b]atrim=0:0.12,highpass=f=1000,highpass=f=1000,highpass=f=1000,volume=3,asoftclip=type=tanh,afade=t=out:st=0.05:d=0.07[crackB];\
[a]${cut},highpass=f=100,highpass=f=100,highpass=f=100,equalizer=f=1800:width_type=o:width=2:g=8,acompressor=threshold=0.02:ratio=10:attack=0.05:release=250:makeup=12[vend];\
[3:a]aformat=channel_layouts=mono,highpass=f=180,highpass=f=180,lowpass=f=$blastlp,afade=t=in:st=0:d=0.002,afade=t=out:st=0.01:d=$blastlen:curve=qsin,volume=12[blast];\
[vend][blast]amix=inputs=2:normalize=0,apad=pad_dur=0.7,${tail}[body];\
[2:a]aformat=channel_layouts=mono,lowpass=f=200,highpass=f=55,afade=t=in:st=0:d=0.005,afade=t=out:st=0.03:d=$thumplen,adelay=15,volume=$thump[thump];\
[body][crackA][crackB]amix=inputs=3:normalize=0:duration=first,volume=$drive,asoftclip=type=tanh[hot];\
[hot][thump]amix=inputs=2:normalize=0:duration=first,alimiter=limit=0.708:attack=0.5:release=60:level=0,aformat=sample_fmts=s16" \
    "$out"
}

# The hall gun: the room chain, a gentler body compressor (it pumped the hall reverb up), the tail 6 dB down after 0.3 s
# and faded out by 2.4 s (40 % shorter).
make_hall_gun() {
  ffmpeg -v error -y -i "$1" -f lavfi -i "anoisesrc=d=0.06:c=white:a=1:s=44100" -f lavfi -i "anoisesrc=d=0.2:c=brown:a=1:s=44100" \
    -f lavfi -i "anoisesrc=d=1:c=pink:a=1:s=44100" -filter_complex "\
[0:a]aformat=sample_rates=44100:channel_layouts=mono,asplit=2[a][b];\
[1:a]aformat=channel_layouts=mono,highpass=f=1000,highpass=f=1000,lowpass=f=6000,afade=t=out:st=0.004:d=0.04,volume=1.8,asoftclip=type=tanh[crackA];\
[b]atrim=0:0.12,highpass=f=1000,highpass=f=1000,highpass=f=1000,volume=3,asoftclip=type=tanh,afade=t=out:st=0.05:d=0.07[crackB];\
[a]highpass=f=100,highpass=f=100,highpass=f=100,equalizer=f=1800:width_type=o:width=2:g=8,acompressor=threshold=0.05:ratio=4:attack=0.05:release=80:makeup=5[vend];\
[3:a]aformat=channel_layouts=mono,highpass=f=180,highpass=f=180,lowpass=f=3500,afade=t=in:st=0:d=0.002,afade=t=out:st=0.01:d=0.5:curve=qsin,volume=12[blast];\
[vend][blast]amix=inputs=2:normalize=0[body];\
[2:a]aformat=channel_layouts=mono,lowpass=f=200,highpass=f=55,afade=t=in:st=0:d=0.005,afade=t=out:st=0.03:d=0.05,adelay=15,volume=30[thump];\
[body][crackA][crackB]amix=inputs=3:normalize=0:duration=first,volume=3.5,asoftclip=type=tanh[hot];\
[hot][thump]amix=inputs=2:normalize=0:duration=first,volume='1-0.5*min(max((t-0.3)/0.3\,0)\,1)':eval=frame,afade=t=out:st=1.2:d=1.2,atrim=0:2.5,alimiter=limit=0.708:attack=0.5:release=60:level=0,aformat=sample_fmts=s16" "$2"
}
# Version 4 (Bruno: "hall echoes a bit too much. i think the shots as-is are good. rocker and launcher sounds like gunshots
# and not a rocket and a grenade being launched"): the room pistol and rifle clips of version 3 are kept as they are (they
# and their hall copies of version 4 are locked (Bruno: "the pistol and rifle shots look good"): an existing clip is rebuilt
# only with REBUILD_GUNS=1 (the noise layers are random).
for c in $CLIPS; do
  case "$c" in
    *) { [ -f "$OUT/$c.wav" ] && [ "${REBUILD_GUNS:-0}" != 1 ]; } || make "$SRC/$c.wav" "$OUT/$c.wav" 0 gun
       { [ -f "$OUT/Hall/$c.wav" ] && [ "${REBUILD_GUNS:-0}" != 1 ]; } || make_hall_gun "$SRC/Hall/$c.wav" "$OUT/Hall/$c.wav" ;;
  esac
  echo "heavy: $c (room, hall)"
done

[ -z "$REPORT" ] && exit 0
mkdir -p "$REPORT"
# The levels and the band shares of the first 0.35 s (tools/spectacle_sfx_bands.py): peak, RMS, % under 120 Hz, 120-500,
# 0.5-2k, 2-8k, over 8k. Targets (2026-11-25): under 120 Hz at most about 35 %, 0.5-8 kHz at least 40 %, RMS -3 dB or more.
BANDS="$ROOT/tools/spectacle_sfx_bands.py"
row() { python3 -I "$BANDS" "$1" | cut -f2-; }
# The tail tone: the RMS of 1.0 to 1.6 kHz after 0.6 s (the rocket's motor whine was there), dBFS.
# The tail: the RMS from 0.6 s to 3 s (the hall echo), dBFS.
tailrms() { ffmpeg -v info -i "$1" -af "atrim=start=0.6:end=3,astats=metadata=0" -f null - 2>&1 | awk -F': ' '/Overall/{o=1} o&&/RMS level dB/{printf "%.1f", $2; exit}'; }
tone() { ffmpeg -v info -i "$1" -af "atrim=start=0.6,highpass=f=1000,highpass=f=1000,lowpass=f=1600,lowpass=f=1600,astats=metadata=0" -f null - 2>&1 | awk -F': ' '/Overall/{o=1} o&&/RMS level dB/{printf "%.1f", $2; exit}'; }
{
  echo -e "clip\tset\tpeak_now\trms_now\tlt120_now\t120_500_now\t500_2k_now\t2k_8k_now\tgt8k_now\tpeak_new\trms_new\tlt120_new\t120_500_new\t500_2k_new\t2k_8k_new\tgt8k_new\ttail_tone_now\ttail_tone_new\ttail_rms_now\ttail_rms_new"
  for c in $CLIPS; do
    echo -e "$c\troom\t$(row "$SRC/$c.wav")\t$(row "$OUT/$c.wav")\t$(tone "$SRC/$c.wav")\t$(tone "$OUT/$c.wav")\t$(tailrms "$SRC/$c.wav")\t$(tailrms "$OUT/$c.wav")"
    echo -e "$c\thall\t$(row "$SRC/Hall/$c.wav")\t$(row "$OUT/Hall/$c.wav")\t$(tone "$SRC/Hall/$c.wav")\t$(tone "$OUT/Hall/$c.wav")\t$(tailrms "$SRC/Hall/$c.wav")\t$(tailrms "$OUT/Hall/$c.wav")"
  done
} > "$REPORT/sfx_levels.tsv"
for c in pistol_shot_1 rifle_shot_1; do
  read -r pn rn l0 m0 a0 b0 h0 pw rw l1 m1 a1 b1 h1 < <(awk -F'\t' -v c="$c" '$1==c && $2=="room" {print $3,$4,$5,$6,$7,$8,$9,$10,$11,$12,$13,$14,$15,$16}' "$REPORT/sfx_levels.tsv")
  ffmpeg -v error -y -i "$SRC/$c.wav" -i "$OUT/$c.wav" -filter_complex "\
[0]apad=whole_dur=3.5,showwavespic=s=1600x260:colors=0x9fb4c8:scale=lin,drawtext=text='NOW  $c    RMS $rn dB    under 120 Hz $l0 pct    0.5-8 kHz $((a0 + b0)) pct':x=20:y=16:fontsize=32:fontcolor=white[w0];\
[1]apad=whole_dur=3.5,showwavespic=s=1600x260:colors=0xffb060:scale=lin,drawtext=text='NEW  crack + body + blast + thump    RMS $rw dB    under 120 Hz $l1 pct    0.5-8 kHz $((a1 + b1)) pct':x=20:y=16:fontsize=32:fontcolor=white[w1];\
[0]apad=whole_dur=3.5,showspectrumpic=s=1600x420:legend=0:fscale=log:color=intensity,drawtext=text='NOW  spectrum (low notes at the bottom)':x=20:y=16:fontsize=30:fontcolor=white[s0];\
[1]apad=whole_dur=3.5,showspectrumpic=s=1600x420:legend=0:fscale=log:color=intensity,drawtext=text='NEW  spectrum (first 0.35 s measured, peak -1 dBFS now, -3 dBFS new)':x=20:y=16:fontsize=30:fontcolor=white[s1];\
[w0][s0][w1][s1]vstack=4" -frames:v 1 "$REPORT/sfx_${c}_now_new.png"
done
mkdir -p "$REPORT/sfx"
for c in pistol_shot_1 rifle_shot_1; do
  cp "$SRC/$c.wav" "$REPORT/sfx/${c}_now.wav"; cp "$OUT/$c.wav" "$REPORT/sfx/${c}_new.wav"
  cp "$SRC/Hall/$c.wav" "$REPORT/sfx/${c}_hall_now.wav"; cp "$OUT/Hall/$c.wav" "$REPORT/sfx/${c}_hall_new.wav"
done
echo "report: $REPORT"
