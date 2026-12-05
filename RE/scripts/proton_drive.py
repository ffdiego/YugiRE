#!/usr/bin/env python3
"""Drive the original Joey running under scripts/proton_capture.sh (Xvfb) with fake X input.

Usage: proton_drive.py RUN_DIR shot OUT.png | click X Y | key NAME | type TEXT | move X Y
RUN_DIR is the scratch/proton-capture.* directory of a live session (it holds the Xauthority).
Needs libX11 and libXtst; screenshots need Pillow. Coordinates are the 800x600 game screen.
"""
import os, sys, time
from ctypes import CDLL, c_char_p, c_int, c_uint, c_ulong, c_void_p

run = sys.argv[1]
os.environ["DISPLAY"] = ":" + os.environ.get("YUGIRE_DISPLAY", "91")
os.environ["XAUTHORITY"] = os.path.join(run, "xauthority")
x11, xtst = CDLL("libX11.so.6"), CDLL("libXtst.so.6")
def bind(lib, name, res, *args):
    f = getattr(lib, name); f.restype = res; f.argtypes = args; return f
opend = bind(x11, "XOpenDisplay", c_void_p, c_char_p)
flush = bind(x11, "XFlush", c_int, c_void_p)
sync = bind(x11, "XSync", c_int, c_void_p, c_int)
keysym = bind(x11, "XStringToKeysym", c_ulong, c_char_p)
keycode = bind(x11, "XKeysymToKeycode", c_uint, c_void_p, c_ulong)
fake_key = bind(xtst, "XTestFakeKeyEvent", c_int, c_void_p, c_uint, c_int, c_ulong)
fake_move = bind(xtst, "XTestFakeMotionEvent", c_int, c_void_p, c_int, c_int, c_int, c_ulong)
fake_button = bind(xtst, "XTestFakeButtonEvent", c_int, c_void_p, c_uint, c_int, c_ulong)
d = opend(None)
if not d:
    sys.exit("cannot open display")

def key(name):
    code = keycode(d, keysym(name.encode()))
    fake_key(d, code, 1, 0); sync(d, 0); time.sleep(0.08)
    fake_key(d, code, 0, 0); sync(d, 0); time.sleep(0.08)

def move(x, y):
    fake_move(d, -1, x, y, 0); sync(d, 0); time.sleep(0.15)

def click(x, y):
    move(x, y)
    fake_button(d, 1, 1, 0); sync(d, 0); time.sleep(0.12)
    fake_button(d, 1, 0, 0); sync(d, 0); time.sleep(0.3)

cmd = sys.argv[2]
if cmd == "shot":
    from PIL import ImageGrab
    ImageGrab.grab().convert("RGB").save(sys.argv[3])
elif cmd == "click": click(int(sys.argv[3]), int(sys.argv[4]))
elif cmd == "move": move(int(sys.argv[3]), int(sys.argv[4]))
elif cmd == "key":
    for name in sys.argv[3:]: key(name)
elif cmd == "type":
    names = {" ": "space", ".": "period", "-": "minus", "_": "underscore"}
    for ch in sys.argv[3]: key(names.get(ch, ch))
else:
    sys.exit("unknown command")
