#!/bin/bash
# HARP MXR (native Linux) replaces the Python "HARP Mixer" in the same TV tile (id "mixer", right half of HDMI-A-1).
# Pending job for ~/harp-hdmi/run-pending.sh:  exit 0 = applied, 3 = still waiting for an idle TV, else failed (rolled back).
# Idempotent: a second run after success changes nothing. The Python mixer files stay in ~/harp-hdmi/mixer for rollback.
# Payload (copied first by the PC):  ~/harp-mxr-stage/harp-mxr-$V.tar.gz + .sha256
V=__VERSION__
H=/home/homeadmin; D=$H/harp-hdmi; S=$H/harp-mxr-stage; B=$D/backup-mxr-20261130; O=/opt/harp-mxr
REG=/etc/ubana/apps.d/mixer.json; RC=$H/.config/labwc/rc.xml
export XDG_RUNTIME_DIR=/run/user/1000 WAYLAND_DISPLAY=wayland-0
exec >> "$D/apply-mxr.log" 2>&1

applied() { [ "$(readlink $O/current 2>/dev/null)" = "$O/$V" ] && grep -q "$O/launch" $REG && grep -q 'harp-mxr --ctl pause-all' "$RC"; }
applied && { echo "$(date) already applied $V"; exit 0; }

# never while the old mixer or a MXR is open (both would own the same PipeWire streams), never while the TV plays
idle() {
  ! pgrep -f 'harp-hdmi/mixer/harp_mixer.py' >/dev/null && ! pgrep -x harp-mxr >/dev/null \
    && curl -s -m5 127.0.0.1:8813/status | grep -q '"state": "IDLE"' && ! pgrep -x mpv >/dev/null \
    && ! grep -q '"state":"loading"' "$H/ytcast/state-hdmi/status.json" 2>/dev/null
}
n=0; for i in $(seq 4320); do if idle; then n=$((n+1)); else n=0; fi; [ $n -ge 6 ] && break; sleep 10; done
[ $n -ge 6 ] || { echo "$(date) still waiting: TV never idle"; exit 3; }
echo "$(date) applying HARP MXR $V"

T=$S/harp-mxr-$V.tar.gz
[ -f "$T" ] && (cd "$S" && sha256sum -c --status "harp-mxr-$V.tar.gz.sha256") || { echo "$(date) FAILED: payload missing or hash mismatch"; exit 4; }
for need in ffmpeg ffprobe pw-cat pw-dump pw-metadata wlrctl wtype; do command -v $need >/dev/null || { echo "$(date) FAILED: $need missing"; exit 4; }; done
{ /sbin/ldconfig -p 2>/dev/null | grep -q 'libSDL2-2.0.so.0' || ls /usr/lib/*/libSDL2-2.0.so.0 >/dev/null 2>&1; } || { echo "$(date) FAILED: libSDL2 missing"; exit 4; }

BASE=$(sh "$D/check.sh" screen 2>&1 | grep "^FAIL" | sort)
mkdir -p "$B"
[ -f "$B/mixer.json" ] || cp -p $REG "$B/mixer.json"
[ -f "$B/rc.xml" ] || cp -p "$RC" "$B/rc.xml"
[ -e "$B/current.link" ] || readlink $O/current > "$B/current.link" 2>/dev/null
cat > "$B/rollback.sh" <<R
#!/bin/bash
# back to the Python HARP Mixer tile; HARP MXR files stay in $O (unused)
export XDG_RUNTIME_DIR=/run/user/1000 WAYLAND_DISPLAY=wayland-0
[ -x $O/current/harp-mxr ] && { $O/current/harp-mxr --ctl quit >/dev/null 2>&1; sleep 2; pkill -x harp-mxr; $O/current/harp-mxr --unmute-all >/dev/null 2>&1; }
sudo -n install -o root -g root -m 644 $B/mixer.json $REG
cp -p $B/rc.xml $RC
kill -HUP "\$(pgrep -f 'labwc -C $H/.config/labwc' | head -1)"
sudo -n rm -f $O/current
sed -i '/^t harp-mxr /d' $D/check.sh
echo "rolled back to the Python HARP Mixer"
R
chmod +x "$B/rollback.sh"
fail() { echo "$(date) FAILED: $1, rolling back"; bash "$B/rollback.sh"; exit 5; }

# 1. files: root-owned under /opt (the app registry only launches root-owned executables)
sudo -n mkdir -p "$O/$V" || fail "mkdir $O"
sudo -n tar -xzf "$T" -C "$O/$V" --no-same-owner || fail "unpack"
sudo -n chown -R root:root "$O/$V"; sudo -n chmod -R go-w "$O/$V"; sudo -n chmod 755 "$O/$V/harp-mxr"
sudo -n install -o root -g root -m 755 "$O/$V/server/launch" "$O/launch" || fail "launcher"
sudo -n ln -sfn "$O/$V" "$O/current" || fail "link"

# 2. the installed binary must run here before the tile points at it (headless: no window, no sound, no stream moved)
HARP_MXR_HEADLESS=1 XDG_CONFIG_HOME=$(mktemp -d) XDG_DATA_HOME=$(mktemp -d) nice -n 19 timeout 120 "$O/current/harp-mxr" --selftest --offline >/dev/null 2>&1 || fail "installed binary failed its offline selftest"

# 3. the tile (same id, same slot) and the global pause key
sudo -n python3 - <<P || fail "app registry"
import json
open("$REG","w").write(json.dumps({"id":"mixer","name":"HARP MXR","icon":"app","argv":["$O/launch"],"wm_class":"com.arbhlabs.harpmxr","added_by":"harp-mxr","added":1796000000}))
P
sudo -n chown root:root $REG; sudo -n chmod 644 $REG
python3 -I -c 'import sys; sys.path.insert(0,"/usr/local/lib/ubana"); import ubana_apps as u; sys.exit(1 if "mixer" in str(u.skipped()) or not u.get("mixer") else 0)' || fail "registry rejects the entry"
# every hotkey from the app's own config becomes a labwc keybind (the app prints them; --exe keeps the stable /current path across versions)
KEYS=$(mktemp)
"$O/current/harp-mxr" --print-labwc-keybinds --exe "$O/current/harp-mxr" > "$KEYS" 2>> "$D/apply-mxr.log" || : > "$KEYS"
python3 - "$RC" "$O" "$KEYS" <<'P' || fail "rc.xml"
import sys, os, re
import xml.dom.minidom as m
p, o, keysfile = sys.argv[1], sys.argv[2], sys.argv[3]
BEGIN, END = "<!-- HARP MXR keys begin -->", "<!-- HARP MXR keys end -->"
s = open(p).read()
# idempotent: drop our previous block, and the old single pause-all keybind written before the markers existed
if BEGIN in s and END in s:
    a, b = s.index(BEGIN), s.index(END) + len(END)
    a = s.rfind("\n", 0, a) + 1
    nl = s.find("\n", b)
    b = nl + 1 if nl >= 0 else len(s)
    s = s[:a] + s[b:]
s = re.sub(r'[ \t]*<!-- HARP MXR: pause or resume both decks[^\n]*-->\n', "", s)
s = re.sub(r'[ \t]*<keybind key="C-A-S-space"><action name="Execute" command="[^"]*harp-mxr --ctl pause-all"/></keybind>\n', "", s)
lines = [l.strip() for l in open(keysfile).read().splitlines() if l.strip().startswith("<keybind ")]
if not lines:   # the app could not print its keys: keep the one that always worked
    lines = ['<keybind key="C-A-S-space"><action name="Execute" command="%s/current/harp-mxr --ctl pause-all"/></keybind>' % o]
def norm(k):
    # leading single capitals are modifiers, the rest is the key (modifier order and key case do not matter)
    parts = k.split("-")
    mods, i = set(), 0
    while i < len(parts) - 1 and parts[i] in ("C", "A", "S", "W", "M", "H"):
        mods.add(parts[i]); i += 1
    return (frozenset(mods), "-".join(parts[i:]).lower())
existing = set(norm(k.getAttribute("key")) for k in m.parseString(s).getElementsByTagName("keybind"))
keep = []
for l in lines:
    k = re.search(r'key="([^"]*)"', l).group(1)
    if norm(k) in existing:
        print("HARP MXR keys: skipped %s (already bound elsewhere in rc.xml)" % k)
    else:
        keep.append(l)
        existing.add(norm(k))
block = "    " + BEGIN + "\n" + "".join("    %s\n" % l for l in keep) + "    " + END + "\n"
i = s.index("  </keyboard>")
s = s[:i] + block + s[i:]
open(p + ".new", "w").write(s)
m.parse(p + ".new")
os.replace(p + ".new", p)
print("HARP MXR keys: %d keybinds written" % len(keep))
P
rm -f "$KEYS"
kill -HUP "$(pgrep -f "labwc -C $H/.config/labwc" | head -1)"; sleep 3

# 4. guards: nothing that passed before may fail now
NEW=$(sh "$D/check.sh" screen 2>&1 | grep "^FAIL" | sort | comm -13 <(printf "%s\n" "$BASE") -)
[ -z "$NEW" ] || fail "guard: $NEW"
python3 - "$D/check.sh" <<'P' || fail "guard line"
import sys
p = sys.argv[1]
L = [l for l in open(p).read().split(chr(10)) if not l.startswith("t harp-mxr ")]
# the regex is quoted and escaped so that pgrep -f cannot match this guard's own command line
q = chr(39)
g = 't harp-mxr sh -c "test -x /opt/harp-mxr/current/harp-mxr && grep -q /opt/harp-mxr/launch /etc/ubana/apps.d/mixer.json && ! pgrep -f ' + q + 'python3.*harp_mixer' + chr(92) + '.py' + q + '"'
i = next((k for k, l in enumerate(L) if l.startswith("t mixer-route")), len(L) - 1)
L.insert(i + 1, g)
open(p, "w").write(chr(10).join(L))
P
sh -n "$D/check.sh" || fail "check.sh syntax"
sh "$D/check.sh" 2>&1 | grep -q "^PASS harp-mxr" || fail "guard harp-mxr does not pass"
echo "$(date) APPLIED HARP MXR $V (tile mixer -> $O/launch). Rollback: bash $B/rollback.sh"
exit 0
