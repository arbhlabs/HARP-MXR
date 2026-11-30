#!/bin/bash
# HARP MXR crash recovery on HARP Server: kill -9 while a live stream sits on a deck sink.
# Proves: no pw-cat child outlives the app, and the next start puts the stream back on its old output.
# Private headless compositor and null sink. The test stream is SILENT (all zeros) and may fall back to the real output
# for a moment after the kill, exactly as a browser tab would: nothing is seen or heard.  usage: crash-test.sh <app dir> <evidence dir>
APP=${1:?app dir}; EV=${2:?evidence dir}; export XDG_RUNTIME_DIR=/run/user/1000
T=$(mktemp -d /tmp/mxr-crash.XXXXXX); mkdir -p "$EV" "$T/labwc" "$T/cfg" "$T/data"; PFX=mxrcrash; F=0; MXR="$APP/harp-mxr"; : > "$EV/crash.txt"
pass() { echo "PASS $1" | tee -a "$EV/crash.txt"; }; fail() { echo "FAIL $1" | tee -a "$EV/crash.txt"; F=1; }
if pgrep -f 'harp-hdmi/mixer/harp_mixer.py' >/dev/null || pgrep -x harp-mxr >/dev/null; then echo "SKIP: a mixer is open"; rm -rf "$T"; exit 3; fi
ctl() { HARP_MXR_NODE_PREFIX=$PFX "$MXR" --ctl "$@" 2>/dev/null; }
cleanup() {
  ctl quit >/dev/null 2>&1; sleep 1; pkill -x harp-mxr 2>/dev/null
  pkill -f "node.name=[m]xrcrashtone" 2>/dev/null; pkill -f "node.name=${PFX}[_]" 2>/dev/null; pkill -f "labwc -C $T/labwc" 2>/dev/null; sleep 0.5
  pkill -f "node.name=[m]xrcrashnull" 2>/dev/null
  HARP_MXR_NODE_PREFIX=$PFX XDG_CONFIG_HOME=$T/cfg XDG_DATA_HOME=$T/data "$MXR" --unmute-all >/dev/null 2>&1; rm -rf "$T"
}
trap cleanup EXIT; trap 'exit 1' TERM INT HUP
links() { pw-dump | python3 -c "
import json,sys
d=json.load(sys.stdin); n={o['id']:o['info']['props'].get('node.name') for o in d if o['type'].endswith('Node')}
for o in d:
    if o['type'].endswith('Link'): print(n.get(o['info']['output-node-id']),'->',n.get(o['info']['input-node-id']))"; }
sed 's/HDMI-A-1/HEADLESS-1/g' "$HOME/.config/labwc/rc.xml" > "$T/labwc/rc.xml"; ls $XDG_RUNTIME_DIR/wayland-* 2>/dev/null > "$T/before"
WLR_BACKENDS=headless WLR_HEADLESS_OUTPUTS=1 WLR_LIBINPUT_NO_DEVICES=1 WLR_RENDERER=pixman setsid nice -n 10 labwc -C "$T/labwc" > "$T/labwc.log" 2>&1 &
for i in $(seq 80); do sleep 0.25; W=$(ls $XDG_RUNTIME_DIR/wayland-* | grep -v lock | grep -vxF -f "$T/before" | head -1); [ -n "$W" ] && break; done
[ -n "$W" ] || { fail "headless compositor"; exit 1; }; W=$(basename "$W")
setsid pw-cat --record --raw --format f32 --rate 44100 --channels 2 -P '{ media.class=Audio/Sink node.name=mxrcrashnull node.description="MXR crash null" }' - > /dev/null 2>&1 &
sleep 1.5
(python3 -c "
import math,struct,sys
n=0; out=sys.stdout.buffer
while True:
    b=bytearray()
    for i in range(4410): b+=struct.pack('<ff',0.0,0.0); n+=1
    out.write(b)" | pw-cat --playback --raw --format f32 --rate 44100 --channels 2 --target mxrcrashnull -P '{ node.name=mxrcrashtone application.name=mxrcrashtone media.name="mxrcrashtone" }' -) > /dev/null 2>&1 &
run() { WAYLAND_DISPLAY=$W SDL_VIDEODRIVER=wayland XDG_CONFIG_HOME=$T/cfg XDG_DATA_HOME=$T/data HARP_MXR_NODE_PREFIX=$PFX HARP_MXR_OUTPUT=mxrcrashnull "$@"; }
run setsid nice -n 10 "$MXR" > "$T/app1.log" 2>&1 &
for i in $(seq 60); do sleep 0.5; [ -n "$(ctl ping)" ] && break; done
for i in $(seq 30); do sleep 0.5; ctl sources | grep -q mxrcrashtone && break; done
R=$(ctl source a mxrcrashtone); echo "pick: $R" >> "$EV/crash.txt"
for i in $(seq 30); do sleep 0.5; links | grep -q "mxrcrashtone -> ${PFX}_deck_a" && break; done
links | grep -q "mxrcrashtone -> ${PFX}_deck_a" && pass "stream is on the deck sink before the crash" || fail "stream not on the deck sink"
CH=$(pgrep -f "node.name=${PFX}[_]" | wc -l); APID=$(pgrep -n -x harp-mxr)
kill -9 "$APID"; sleep 3
LEFT=$(pgrep -f "node.name=${PFX}[_]" | wc -l)
[ "$LEFT" = 0 ] && pass "kill -9: all $CH pw-cat children died with the app" || fail "kill -9 left $LEFT of $CH pw-cat children"
links | grep "mxrcrashtone" > "$EV/crash-links-after-kill.txt"; echo "after kill: $(tr '\n' ';' < "$EV/crash-links-after-kill.txt")" >> "$EV/crash.txt"
{ echo "--- journal:"; cat "$T"/data/HARP-MXR/*journal* "$T"/data/HARP-MXR/*.json 2>/dev/null | head -20; echo "--- metadata:"; pw-metadata -n default 2>/dev/null | grep -i "target" | tail -5; echo "--- node:"; pw-dump | python3 -c "
import json,sys
for o in json.load(sys.stdin):
    p=o.get('info',{}).get('props',{})
    if p.get('node.name')=='mxrcrashtone': print(o['id'], p.get('object.serial'), p.get('media.class'), p.get('target.object'))"; ls "$T"/data/HARP-MXR/; } > "$EV/crash-state.txt" 2>&1
run setsid nice -n 10 "$MXR" > "$T/app2.log" 2>&1 &
for i in $(seq 60); do sleep 0.5; [ -n "$(ctl ping)" ] && break; done
for i in $(seq 20); do sleep 0.5; links | grep -q "mxrcrashtone -> mxrcrashnull" && break; done
links | grep -q "mxrcrashtone -> mxrcrashnull" && pass "next start put the stream back on its old output (after ${i} x 0.5 s)" || fail "stream not restored after restart"
grep -h "recovery\|restored" "$T/data/HARP-MXR/"*.log | tail -3 >> "$EV/crash.txt"
ctl quit >/dev/null; for i in $(seq 48); do pgrep -x harp-mxr >/dev/null || break; sleep 0.25; done
echo "RESULT $([ $F = 0 ] && echo ALL PASS || echo FAILED)" | tee -a "$EV/crash.txt"; exit $F
