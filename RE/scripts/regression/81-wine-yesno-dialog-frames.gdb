# 81 — V33: native yes/no dialog (type 1, 0043F740) frames under Proton.
# Injects a type-1 request and calls the native UI dispatcher (FUN_005BF9C0) during
# the CPU x CPU demo, with the in-memory dlg 0x10D text, then logs every Draw
# (0043FCE0) with counters and saves a screenshot at each Draw entry (it shows
# the PREVIOUS presented frame). XTest input after the window settles:
#   YUGIRE_YESNO_ACTION = no | yes | right | none (default no).
# YUGIRE_YESNO_DLG=0xCC goes through FUN_005BF800 (real text conversion);
# otherwise YUGIRE_YESNO_TEXT is located in memory and passed verbatim.
# Output: JSON lines in $YUGIRE_PROBE_OUT, PNGs next to it.
# Usage: scripts/proton_capture.sh scripts/regression/81-wine-yesno-dialog-frames.gdb 240
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os, ctypes, time

out_path = os.environ.get("YUGIRE_PROBE_OUT", "/tmp/yesno.jsonl")
frames_dir = os.path.join(os.path.dirname(out_path), "frames")
os.makedirs(frames_dir, exist_ok=True)
out = open(out_path, "a", buffering=1)
action = os.environ.get("YUGIRE_YESNO_ACTION", "no")
dlg_id = int(os.environ["YUGIRE_YESNO_DLG"], 0) if os.environ.get("YUGIRE_YESNO_DLG") else None
start_after = int(os.environ.get("YUGIRE_YESNO_START", "40"))
# Any exact dlg_texteng.bin entry already resident in memory (no %s expansion).
TEXT = os.environ.get("YUGIRE_YESNO_TEXT", "Activate the effect of a card?").encode("latin1") + b"\x00"

def reg(name):
    return int(gdb.parse_and_eval("$" + name)) & 0xffffffff

def read(address, size=4):
    return int.from_bytes(gdb.selected_inferior().read_memory(address, size), "little")

def sread(address, size=4):
    v = read(address, size)
    return v - (1 << (8 * size)) if v >> (8 * size - 1) else v

def write(address, value, size=4):
    gdb.selected_inferior().write_memory(address, (value & ((1 << 8 * size) - 1)).to_bytes(size, "little"))

def emit(kind, **fields):
    out.write(json.dumps(dict(kind=kind, t=round(time.time(), 3), **fields)) + "\n")

def find_text():
    inferior = gdb.selected_inferior()
    with open(f"/proc/{inferior.pid}/maps") as maps:
        for line in maps:
            parts = line.split()
            lo, hi = (int(x, 16) for x in parts[0].split("-"))
            if "r" not in parts[1] or hi > 0x80000000 or hi - lo > 0x4000000:
                continue
            try:
                hit = inferior.search_memory(lo, hi - lo, TEXT)
            except gdb.MemoryError:
                continue
            if hit is not None:
                return hit
    return None

x11 = ctypes.CDLL("libX11.so.6")
xtst = ctypes.CDLL("libXtst.so.6")
x11.XOpenDisplay.restype = ctypes.c_void_p
display = x11.XOpenDisplay(None)

def pointer(x, y):
    xtst.XTestFakeMotionEvent(ctypes.c_void_p(display), -1, x, y, 0)
    x11.XFlush(ctypes.c_void_p(display))

def button(number, down):
    xtst.XTestFakeButtonEvent(ctypes.c_void_p(display), number, 1 if down else 0, 0)
    x11.XFlush(ctypes.c_void_p(display))

def grab(name):
    try:
        from PIL import ImageGrab
        ImageGrab.grab().convert("RGB").save(os.path.join(frames_dir, name))
    except Exception as error:
        emit("grab-error", error=str(error))

state = dict(calls=0, injected=False, text=None, draws=0, settled=0, step=0, closed_at=None, after_close=0)

class Probe(gdb.Breakpoint):
    def __init__(self, address):
        super().__init__(f"*{address:#x}", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)

def set_reg(name, value):
    gdb.execute(f"set ${name} = {value & 0xffffffff:#x}", to_string=True)

class Host(Probe):
    """FUN_005B9170 (duel queue enqueue) runs on the main thread during the
    demo. Its entry is used once as a call site: push the entry as the return
    address and jump to the dispatcher 005BF9C0 (cdecl, no arguments), which
    is otherwise reached only from the human prompt builder 0040BE00. On the
    return to the entry, the caller-saved registers are restored."""
    def stop(self):
        state["calls"] += 1
        saved = state.get("saved")
        if saved is not None and reg("esp") == saved["esp"] - 4 and state.get("phase") == "message":
            # Back from FUN_005BF800(dlg id): it cleared the type; set type 1
            # (as FUN_005BF9A0(1,0) does) and call the dispatcher next.
            write(0x00a53770, 1)
            write(0x00a53758, 0)
            state["phase"] = "dispatch"
            emit("message", text_ptr=read(0x00a53764), flag=read(0x00a53774, 1))
            set_reg("eip", 0x005bf9c0)  # the return address is still on the stack
            write(saved["esp"] - 4, saved["eip"])
            return False
        if saved is not None and reg("esp") == saved["esp"]:
            for name, value in state.pop("saved").items():
                if name != "eip":
                    set_reg(name, value)
            emit("dispatched", window=read(read(0x005f3280) + 0x1308))
            return False
        if state["closed_at"] is not None:
            state["after_close"] += 1
            if state["after_close"] >= 40:
                emit("done", calls=state["calls"])
                gdb.post_event(lambda: (gdb.execute("detach"), gdb.execute("quit")))
            return False
        if state["injected"] or state["calls"] < start_after:
            return False
        scene = read(0x005f3280)
        if scene == 0 or read(scene + 0x1308) != 0 or read(0x00a53774, 1) != 0:
            return False
        esp, eip = reg("esp"), reg("eip")
        state["saved"] = dict(eax=reg("eax"), ecx=reg("ecx"), edx=reg("edx"), esp=esp, eip=eip)
        grab("before.png")
        if dlg_id is not None:
            # Real path: FUN_005BF800(id) looks the text up (005BF590 converts
            # @n -> <FONT ...> and \n -> <BR>) and raises the request flag.
            emit("inject", calls=state["calls"], dlg=dlg_id, scene=scene)
            write(esp - 4, dlg_id)
            write(esp - 8, eip)
            set_reg("esp", esp - 8)
            set_reg("eip", 0x005bf800)
            state["phase"] = "message"
            state["injected"] = True
            return False
        text = find_text()
        emit("inject", calls=state["calls"], text=text, scene=scene)
        if text is None:
            state.pop("saved")
            return False
        write(0x00a53770, 1)
        write(0x00a53758, 0)
        write(0x00a53764, text)
        write(0x00a53774, 1, 1)
        write(esp - 4, eip)
        set_reg("esp", esp - 4)
        set_reg("eip", 0x005bf9c0)
        state["injected"] = True
        return False

class Draw(Probe):
    def stop(self):
        this = reg("ecx")
        if read(this) != 0x005dad68:
            return False
        state["draws"] += 1
        n = state["draws"]
        yes, no = this + 0xe8, this + 0x120
        counter = sread(this + 0x14)
        record = dict(draw=n, this=this, counter=counter, x=sread(this + 0x1c), y=sread(this + 0x20),
                      width=sread(this + 0x2c), height=sread(this + 0x30), pending=read(this + 0x19, 1),
                      result=sread(this + 0x10))
        for name, b in (("yes", yes), ("no", no)):
            record[name] = dict(id=read(b + 0x30), lx=sread(b + 0x14), ox=sread(b + 0x18), ly=sread(b + 0x1c),
                                oy=sread(b + 0x20), hover=read(b + 0x28), press=sread(b + 0x2c),
                                held=read(b + 0x25, 1), clicked=read(b + 0x26, 1))
        emit("draw", **record)
        grab(f"draw-{n:03d}.png")
        if counter == 0 and record["pending"] == 0:
            state["settled"] += 1
            s = state["settled"]
            target = no if action == "no" else yes
            cx = sread(target + 0x14) + sread(target + 0x18)
            cy = sread(target + 0x1c) + sread(target + 0x20)
            if s == 12 and action in ("no", "yes"):
                pointer(cx, cy); emit("input", what="move", x=cx, y=cy)
            elif s == 20 and action in ("no", "yes"):
                button(1, True); emit("input", what="left-down")
            elif s == 22 and action in ("no", "yes"):
                button(1, False); emit("input", what="left-up")
            elif s == 20 and action == "right":
                button(3, True); emit("input", what="right-down")
            elif s == 22 and action == "right":
                button(3, False); emit("input", what="right-up")
        return False

class Close(Probe):
    def stop(self):
        this = reg("ecx")
        if read(this) != 0x005dad68:
            return False
        emit("close", result=sread(reg("esp") + 4), counter=sread(this + 0x14), draws=state["draws"])
        state["closed_at"] = state["draws"]
        return False

probes = [Host(0x005b9170), Draw(0x0043fce0), Close(0x0043e0a0)]
end
continue
quit
