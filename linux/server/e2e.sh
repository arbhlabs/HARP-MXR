#!/bin/bash
# HARP MXR Linux end-to-end test on HARP Server. Nothing appears on the laptop panel or the TV and nothing is heard:
# private headless labwc, private PipeWire null sink, own node prefix, own config/data dirs.
# usage: e2e.sh <unpacked app dir> <evidence dir>      exit 0 = every check passed
APP=${1:?app dir}; EV=${2:?evidence dir}; HERE=$(cd "$(dirname "$0")" && pwd)
export XDG_RUNTIME_DIR=/run/user/1000
T=$(mktemp -d /tmp/mxr-e2e.XXXXXX); mkdir -p "$EV" "$T/labwc" "$T/cfg" "$T/data"
PFX=mxrtest; F=0; MXR="$APP/harp-mxr"
pass() { echo "PASS $1"; echo "PASS $1" >> "$EV/e2e.txt"; }
fail() { echo "FAIL $1"; echo "FAIL $1" >> "$EV/e2e.txt"; F=1; }
: > "$EV/e2e.txt"
# the virtual pad is visible to every pad reader: never test while the old mixer (reads /dev/input/js*) or a live MXR is open
if pgrep -f 'harp-hdmi/mixer/harp_mixer.py' >/dev/null || pgrep -x harp-mxr >/dev/null; then echo "SKIP: a mixer is open on the Server; try again later"; rmdir "$T/labwc" "$T/cfg" "$T/data" "$T"; exit 3; fi
ctl() { HARP_MXR_NODE_PREFIX=$PFX "$MXR" --ctl "$@" 2>/dev/null; }
jq1() { python3 -c "import json,sys
try:
    d=json.loads(sys.stdin.read().strip().splitlines()[-1])
    for k in sys.argv[1].split('.'): d=d[int(k)] if isinstance(d,list) else d[k]
    print(d)
except Exception as e: print('')" "$1"; }
cleanup() {
  ctl quit >/dev/null; sleep 1
  # test streams first, their sink last: a stream that outlives its sink could fall back to a real output
  for n in tone1 tone2 app labwc null; do p="$T/$n.pid"; [ -f "$p" ] || continue; q=$(cat "$p"); pkill -P "$q" 2>/dev/null; kill -- -"$q" 2>/dev/null; kill "$q" 2>/dev/null; done
  pkill -f "node.name=[m]xrtone_" 2>/dev/null; pkill -f "node.name=${PFX}[_]" 2>/dev/null
  pkill -f "labwc -C $T/labwc" 2>/dev/null; sudo -n pkill -f "$HERE/vpad.py" 2>/dev/null
  HARP_MXR_NODE_PREFIX=$PFX XDG_CONFIG_HOME=$T/cfg XDG_DATA_HOME=$T/data "$MXR" --unmute-all >/dev/null 2>&1
  rm -rf "$T"
}
trap cleanup EXIT; trap 'exit 1' TERM INT HUP

# --- 1. private compositor: one 1920x1080 output, same window rules as the live session
sed 's/HDMI-A-1/HEADLESS-1/g' "$HOME/.config/labwc/rc.xml" > "$T/labwc/rc.xml"
ls $XDG_RUNTIME_DIR/wayland-* 2>/dev/null > "$T/before"
WLR_BACKENDS=headless WLR_HEADLESS_OUTPUTS=1 WLR_LIBINPUT_NO_DEVICES=1 WLR_RENDERER=${E2E_RENDERER:-pixman} setsid nice -n 10 labwc -C "$T/labwc" > "$T/labwc.log" 2>&1 &
echo $! > "$T/labwc.pid"
for i in $(seq 80); do sleep 0.25; W=$(ls $XDG_RUNTIME_DIR/wayland-* | grep -v lock | grep -vxF -f "$T/before" | head -1); [ -n "$W" ] && break; done
[ -n "$W" ] || { fail "headless compositor"; exit 1; }
W=$(basename "$W"); WAYLAND_DISPLAY=$W wlr-randr --output HEADLESS-1 --custom-mode 1920x1080
pass "headless compositor $W"

# --- 2. private output sink (discarded) and two private test streams (never linked to a real device)
setsid pw-cat --record --raw --format f32 --rate 44100 --channels 2 -P "{ media.class=Audio/Sink node.name=mxre2e_null node.description=\"MXR test null\" }" - > /dev/null 2>&1 &
echo $! > "$T/null.pid"; sleep 1.5
tone() { python3 -c "
import math,struct,sys
f,bpm=float(sys.argv[1]),float(sys.argv[2]); sr=44100; out=sys.stdout.buffer
n=0
while True:
    b=bytearray()
    for i in range(4410):
        t=n/sr; beat=(t*bpm/60)%1
        v=0.25*math.sin(2*math.pi*f*t)+(0.5*math.sin(2*math.pi*60*t)*math.exp(-beat*12))
        b+=struct.pack('<ff',v,v); n+=1
    out.write(b)
" "$1" "$2" | pw-cat --playback --raw --format f32 --rate 44100 --channels 2 --target mxre2e_null -P "{ node.name=$3 application.name=$3 media.name=\"$3\" node.dont-fallback=true }" - ; }
(tone 440 120 mxrtone_one) > /dev/null 2>&1 & echo $! > "$T/tone1.pid"
(tone 660 126 mxrtone_two) > /dev/null 2>&1 & echo $! > "$T/tone2.pid"
ffmpeg -v error -y -f lavfi -i "sine=frequency=330:duration=40" -ac 2 -ar 44100 "$T/track.flac" && ffmpeg -v error -y -f lavfi -i "sine=frequency=550:duration=40" -ac 2 -ar 44100 -b:a 192k "$T/track.mp3"

# --- 3. the app, native Wayland, right half of the output
run() { WAYLAND_DISPLAY=$W SDL_VIDEODRIVER=wayland XDG_CONFIG_HOME=$T/cfg XDG_DATA_HOME=$T/data HARP_MXR_NODE_PREFIX=$PFX HARP_MXR_OUTPUT=mxre2e_null HARP_MXR_UISTATS=1 "$@"; }
run setsid nice -n 10 "$MXR" > "$T/app.log" 2>&1 &
echo $! > "$T/app.pid"
for i in $(seq 60); do sleep 0.5; WAYLAND_DISPLAY=$W wlrctl toplevel find app_id:com.arbhlabs.harpmxr 2>/dev/null && break; done
if WAYLAND_DISPLAY=$W wlrctl toplevel find app_id:com.arbhlabs.harpmxr 2>/dev/null; then pass "window opens on Wayland (app_id com.arbhlabs.harpmxr)"; else fail "window"; tail -20 "$T/app.log"; exit 1; fi
APID=$(pgrep -n -x harp-mxr)
grep -q wayland "/proc/$APID/maps" && ! grep -qi 'libX11' "/proc/$APID/maps" && pass "native Wayland (no libX11 mapped)" || echo "NOTE: X11 libs mapped (check SDL driver in log)"
sleep 3; WAYLAND_DISPLAY=$W grim -o HEADLESS-1 "$EV/01-maximised-1920x1080.png" && pass "screenshot full"
WAYLAND_DISPLAY=$W wlrctl toplevel focus app_id:com.arbhlabs.harpmxr; sleep 0.3
WAYLAND_DISPLAY=$W wtype -M ctrl -M alt -M logo -k F12; sleep 2
WAYLAND_DISPLAY=$W grim -o HEADLESS-1 "$EV/02-tv-right-half.png" && pass "screenshot TV right half"

# a second start (the TV tile pressed again): a 2 s notice window with the same app id, the running mixer untouched
nwin() { WAYLAND_DISPLAY=$W wlrctl toplevel list 2>/dev/null | grep -c '^com.arbhlabs.harpmxr'; }
run "$MXR" --notice > "$T/notice.log" 2>&1 & NP=$!
N2=0; for i in $(seq 40); do sleep 0.25; [ "$(nwin)" -ge 2 ] && { N2=1; WAYLAND_DISPLAY=$W grim -o HEADLESS-1 "$EV/02b-already-open-notice.png"; break; }; done
wait $NP; sleep 0.5
[ $N2 = 1 ] && [ "$(nwin)" = 1 ] && [ "$(pgrep -n -x harp-mxr)" = "$APID" ] && pass "second start: notice window opens and closes, the running mixer keeps its process" || fail "second start notice (seen=$N2 windows now=$(nwin))"

sample() { ps -o rss=,pcpu= -p $APID | awk '{printf "%d %.1f\n",$1/1024,$2}'; }
cpu() { a=$(awk '{print $14+$15}' /proc/$APID/stat); sleep "$1"; b=$(awk '{print $14+$15}' /proc/$APID/stat); echo "scale=1; ($b-$a)*100/$(getconf CLK_TCK)/$1" | bc; }
S=$(ctl status); echo "$S" > "$EV/status-idle.json"
[ -n "$(echo "$S" | jq1 version)" ] && pass "ctl status" || fail "ctl status"
IDLE_CPU=$(cpu 15); IDLE_RSS=$(sample | cut -d' ' -f1)
echo "idle: rss ${IDLE_RSS} MB, cpu ${IDLE_CPU} % of one core" | tee -a "$EV/e2e.txt"

# --- 4. live decks: both test streams picked as sources, levels must be non-zero, and they leave the null sink
ctl sources > "$EV/sources.json"
grep -q mxrtone_one "$EV/sources.json" && grep -q mxrtone_two "$EV/sources.json" && pass "both streams listed under SOURCE" || fail "sources list"
ctl source a mxrtone_one >/dev/null; ctl source b mxrtone_two >/dev/null; ctl crossfader 0.5 >/dev/null
# a live deck plays behind its look-ahead buffer (10 s by default), so the level appears after that
for i in $(seq 30); do sleep 1; S=$(ctl status); python3 -c "import sys; sys.exit(0 if float('$(echo "$S" | jq1 decks.0.level)' or 0)>0.01 and float('$(echo "$S" | jq1 decks.1.level)' or 0)>0.01 else 1)" && break; done; echo "levels after ${i}s" >> "$EV/e2e.txt"
S=$(ctl status); echo "$S" > "$EV/status-live.json"
LA=$(echo "$S" | jq1 decks.0.level); LB=$(echo "$S" | jq1 decks.1.level)
python3 -c "import sys; sys.exit(0 if float('$LA' or 0)>0.01 and float('$LB' or 0)>0.01 else 1)" && pass "live capture levels A=$LA B=$LB" || fail "live capture levels A=$LA B=$LB"
pw-dump | python3 -c "
import json,sys
d=json.load(sys.stdin); n={o['id']:o['info']['props'].get('node.name') for o in d if o['type'].endswith('Node')}
l=[(n.get(o['info']['output-node-id']),n.get(o['info']['input-node-id'])) for o in d if o['type'].endswith('Link')]
ok=any(a=='mxrtone_one' and b=='${PFX}_deck_a' for a,b in l) and any(a=='mxrtone_two' and b=='${PFX}_deck_b' for a,b in l) and not any(str(a).startswith('mxrtone') and b=='mxre2e_null' for a,b in l) and any(a=='${PFX}_out' and b=='mxre2e_null' for a,b in l)
sys.exit(0 if ok else 1)" && pass "streams re-routed through the decks, mix goes to the chosen output only" || fail "routing links"
WAYLAND_DISPLAY=$W grim -o HEADLESS-1 "$EV/03-two-live-decks.png"
top -H -b -d 8 -n 2 -p $APID | awk '/^top/{n++} n==2' | sed -n 7,16p > "$EV/threads-mixing.txt"
MIX_CPU=$(cpu 20); MIX_RSS=$(sample | cut -d' ' -f1)
echo "mixing two live decks: rss ${MIX_RSS} MB, cpu ${MIX_CPU} % of one core" | tee -a "$EV/e2e.txt"
[ "$MIX_RSS" -lt 400 ] && pass "RSS under 400 MB while mixing ($MIX_RSS MB)" || fail "RSS $MIX_RSS MB"

# --- 5. controller: virtual Xbox pad; crossfader, focus deck and FX must respond
C0=$(ctl status | jq1 crossfader)
sudo -n python3 "$HERE/vpad.py" "wait 1; tap rb; wait 0.6; axis ly -1; wait 1.2; axis ly 0; wait 0.4; axis rx 0.9; wait 4.0" > "$T/vpad.log" 2>&1 &
VP=$!; sleep 4.2; S1=$(ctl status); sleep 2.2; S2=$(ctl status); wait $VP
echo "$S1" > "$EV/status-pad-mid.json"; echo "$S2" > "$EV/status-pad-fx.json"
[ "$(echo "$S1" | jq1 controller.connected)" != "0" ] && [ -n "$(echo "$S1" | jq1 controller.connected)" ] && pass "virtual Xbox pad detected" || fail "pad not detected"
[ "$(echo "$S1" | jq1 focus | tr A-Z a-z)" = "b" ] && pass "RB focuses deck B" || fail "RB focus (focus=$(echo "$S1" | jq1 focus))"
C1=$(echo "$S1" | jq1 crossfader); [ -n "$C1" ] && [ "$C1" != "$C0" ] && pass "left stick moved the crossfader ($C0 -> $C1)" || fail "crossfader did not move ($C0 -> $C1)"
python3 -c "import sys; sys.exit(0 if float('$(echo "$S2" | jq1 fx.amount)' or 0)>0.2 else 1)" && pass "right stick drives FX (amount $(echo "$S2" | jq1 fx.amount), $(echo "$S2" | jq1 fx.active))" || fail "FX amount"
WAYLAND_DISPLAY=$W grim -o HEADLESS-1 "$EV/04-after-pad.png"

# --- 6. file decks through ffmpeg, pause-all, Auto Mix on
ctl release a >/dev/null; ctl release b >/dev/null; sleep 3
pw-dump | python3 -c "
import json,sys
d=json.load(sys.stdin); n={o['id']:o['info']['props'].get('node.name') for o in d if o['type'].endswith('Node')}
l=[(n.get(o['info']['output-node-id']),n.get(o['info']['input-node-id'])) for o in d if o['type'].endswith('Link')]
sys.exit(0 if any(a=='mxrtone_one' and b=='mxre2e_null' for a,b in l) and any(a=='mxrtone_two' and b=='mxre2e_null' for a,b in l) else 1)" && pass "release gives both streams back to their old output" || fail "release did not restore the streams"
ctl load a "$T/track.flac" >/dev/null; ctl load b "$T/track.mp3" >/dev/null; sleep 5; ctl play a >/dev/null; ctl play b >/dev/null; sleep 4
S=$(ctl status); echo "$S" > "$EV/status-files.json"
[ "$(echo "$S" | jq1 decks.0.kind)" = "file" ] && [ "$(echo "$S" | jq1 decks.1.kind)" = "file" ] && python3 -c "import sys; sys.exit(0 if float('$(echo "$S" | jq1 decks.0.level)' or 0)>0.01 and float('$(echo "$S" | jq1 decks.1.level)' or 0)>0.01 else 1)" && pass "file decks play (FLAC + MP3 through ffmpeg)" || fail "file decks"
WAYLAND_DISPLAY=$W grim -o HEADLESS-1 "$EV/05-two-file-decks.png"
ctl pause-all >/dev/null; sleep 1.5; [ "$(ctl status | jq1 decks.0.paused)" = "True" ] && pass "pause-all (global hotkey path)" || fail "pause-all"
ctl pause-all >/dev/null; ctl automix on >/dev/null; sleep 2; [ "$(ctl status | jq1 automix.on)" = "True" ] && pass "Auto Mix on" || fail "Auto Mix on"
ctl mix-now >/dev/null; sleep 6; WAYLAND_DISPLAY=$W grim -o HEADLESS-1 "$EV/06-automix.png"; ctl status > "$EV/status-automix.json"
FILE_RSS=$(sample | cut -d' ' -f1); echo "two file decks + Auto Mix: rss ${FILE_RSS} MB" | tee -a "$EV/e2e.txt"

# --- 7. clean exit: no child left, no stream left on a deck sink
ctl quit >/dev/null; Q0=$(date +%s.%N)
# a normal close; the app forces its own exit after 10 s, so 12 s is the bound
for i in $(seq 48); do pgrep -x harp-mxr >/dev/null || break; sleep 0.25; done
QS=$(echo "$(date +%s.%N) - $Q0" | bc | cut -c1-4)
pgrep -x harp-mxr >/dev/null && fail "app still running 12 s after quit" || pass "quit (${QS} s)"; sleep 1
pgrep -f "node.name=${PFX}_" >/dev/null && fail "pw-cat children left behind" || pass "no child processes left"
grep -iE "exception|unhandled" "$T/app.log" | head -5 > "$EV/app-exceptions.txt"; cp "$T/app.log" "$EV/app.log"; cp "$T/data/HARP-MXR/"*.log "$EV/" 2>/dev/null
[ -s "$EV/app-exceptions.txt" ] && echo "NOTE: exceptions in app log (see app-exceptions.txt)"
echo "RESULT $([ $F = 0 ] && echo ALL PASS || echo FAILED)" | tee -a "$EV/e2e.txt"
exit $F
