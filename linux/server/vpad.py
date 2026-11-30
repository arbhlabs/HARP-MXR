#!/usr/bin/env python3
"""Virtual Xbox 360 pad through /dev/uinput (stdlib only; run as root). Used by the HARP MXR Linux end-to-end test.

usage: vpad.py "<step>; <step>; ..."
steps: wait <seconds> | btn <a|b|x|y|lb|rb|back|start|guide|l3|r3> <0|1> | tap <button> [seconds]
       axis <lx|ly|rx|ry> <-1..1> | trig <lt|rt> <0..1> | hat <x|y> <-1|0|1>
The device exists only while this process runs. It prints READY once the pad is created.
"""
import fcntl
import os
import struct
import sys
import time

EV_SYN, EV_KEY, EV_ABS = 0, 1, 3
BTN = {"a": 0x130, "b": 0x131, "x": 0x133, "y": 0x134, "lb": 0x136, "rb": 0x137, "back": 0x13A, "start": 0x13B,
       "guide": 0x13C, "l3": 0x13D, "r3": 0x13E}
AXIS = {"lx": 0, "ly": 1, "rx": 3, "ry": 4}
TRIG = {"lt": 2, "rt": 5}
HAT = {"x": 0x10, "y": 0x11}
UI_SET_EVBIT, UI_SET_KEYBIT, UI_SET_ABSBIT, UI_DEV_CREATE, UI_DEV_DESTROY = 0x40045564, 0x40045565, 0x40045567, 0x5501, 0x5502


def main():
    script = sys.argv[1] if len(sys.argv) > 1 else "wait 1"
    fd = os.open("/dev/uinput", os.O_WRONLY | os.O_NONBLOCK)
    for bit in (EV_KEY, EV_ABS):
        fcntl.ioctl(fd, UI_SET_EVBIT, bit)
    for code in BTN.values():
        fcntl.ioctl(fd, UI_SET_KEYBIT, code)
    absmax, absmin, flat = [0] * 64, [0] * 64, [0] * 64
    for code in AXIS.values():
        fcntl.ioctl(fd, UI_SET_ABSBIT, code); absmin[code], absmax[code], flat[code] = -32768, 32767, 128
    for code in TRIG.values():
        fcntl.ioctl(fd, UI_SET_ABSBIT, code); absmax[code] = 255
    for code in HAT.values():
        fcntl.ioctl(fd, UI_SET_ABSBIT, code); absmin[code], absmax[code] = -1, 1
    name = b"Microsoft X-Box 360 pad"
    dev = struct.pack("80sHHHHI", name, 0x03, 0x045E, 0x028E, 0x0114, 0)
    dev += struct.pack("64i", *absmax) + struct.pack("64i", *absmin) + struct.pack("64i", *([0] * 64)) + struct.pack("64i", *flat)
    os.write(fd, dev)
    fcntl.ioctl(fd, UI_DEV_CREATE)

    def emit(kind, code, value):
        now = time.time()
        os.write(fd, struct.pack("llHHi", int(now), int((now % 1) * 1e6), kind, code, value))
        os.write(fd, struct.pack("llHHi", int(now), int((now % 1) * 1e6), EV_SYN, 0, 0))

    try:
        time.sleep(1.5)                      # let udev and readers see the device
        print("READY", flush=True)
        for step in (s.strip() for s in script.split(";")):
            if not step:
                continue
            p = step.split()
            if p[0] == "wait":
                time.sleep(float(p[1]))
            elif p[0] == "btn":
                emit(EV_KEY, BTN[p[1]], int(p[2]))
            elif p[0] == "tap":
                emit(EV_KEY, BTN[p[1]], 1); time.sleep(float(p[2]) if len(p) > 2 else 0.12); emit(EV_KEY, BTN[p[1]], 0)
            elif p[0] == "axis":
                emit(EV_ABS, AXIS[p[1]], max(-32768, min(32767, int(float(p[2]) * 32767))))
            elif p[0] == "trig":
                emit(EV_ABS, TRIG[p[1]], max(0, min(255, int(float(p[2]) * 255))))
            elif p[0] == "hat":
                emit(EV_ABS, HAT[p[1]], int(p[2]))
            else:
                raise SystemExit("unknown step: " + step)
            print("did", step, flush=True)
    finally:
        fcntl.ioctl(fd, UI_DEV_DESTROY)
        os.close(fd)


if __name__ == "__main__":
    main()
