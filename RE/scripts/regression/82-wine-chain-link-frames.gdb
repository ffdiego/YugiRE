# 82 — V23/V35: native chain-link indicators (0041F5C0/0041F830/0041F870) under Proton.
# During the CPU x CPU demo, enqueues through FUN_005B9170 the same entries that
# 005BA230 emits for a two-link chain on side 0, Spell/Trap zones 5 and 6:
#   0x000A zone 5 number 1, 0x000A zone 6 number 2   (shown when a chain closes)
# and later, once both have reached the held counter 128:
#   0x000B zone 6 number 2, then 0x000B zone 5 number 1  (top link first)
# Logs every 0041F830 update (this, counter, release flag, wall time) and saves a
# screenshot at selected 0041F870 draws (each shows the PREVIOUS presented frame).
# Output: JSON lines in $YUGIRE_PROBE_OUT, PNGs in frames/ next to it.
# Usage: scripts/proton_capture.sh scripts/regression/82-wine-chain-link-frames.gdb 240
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os, time

out_path = os.environ.get("YUGIRE_PROBE_OUT", "/tmp/chain.jsonl")
frames_dir = os.path.join(os.path.dirname(out_path), "frames")
os.makedirs(frames_dir, exist_ok=True)
out = open(out_path, "a", buffering=1)
start_after = int(os.environ.get("YUGIRE_CHAIN_START", "60"))
SIDE = int(os.environ.get("YUGIRE_CHAIN_SIDE", "0"))

def reg(name):
    return int(gdb.parse_and_eval("$" + name)) & 0xffffffff

def read(address, size=4):
    return int.from_bytes(gdb.selected_inferior().read_memory(address, size), "little")

def sread(address, size=4):
    v = read(address, size)
    return v - (1 << (8 * size)) if v >> (8 * size - 1) else v

def write(address, value, size=4):
    gdb.selected_inferior().write_memory(address, (value & ((1 << 8 * size) - 1)).to_bytes(size, "little"))

def set_reg(name, value):
    gdb.execute(f"set ${name} = {value & 0xffffffff:#x}", to_string=True)

def emit(kind, **fields):
    out.write(json.dumps(dict(kind=kind, t=round(time.time(), 4), **fields)) + "\n")

def grab(name):
    try:
        from PIL import ImageGrab
        ImageGrab.grab().convert("RGB").save(os.path.join(frames_dir, name))
    except Exception as error:
        emit("grab-error", error=str(error))

# Entries to enqueue: (opcode word, zone, number). Released in two stages.
SHOW = [((SIDE << 15) | 0x0A, 5, 1), ((SIDE << 15) | 0x0A, 6, 2)]
RELEASE = [((SIDE << 15) | 0x0B, 6, 2), ((SIDE << 15) | 0x0B, 5, 1)]
state = dict(calls=0, pending=[], stage="wait", objects={}, draws=0, held_since=None, done_at=None)

class Probe(gdb.Breakpoint):
    def __init__(self, address):
        super().__init__(f"*{address:#x}", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)

class Host(Probe):
    """At the entry of FUN_005B9170 (cdecl, 4 args), first call it with one of
    our entries: build [ret=entry][op][zone][number][0] below the stack and
    resume at the entry (GDB steps over this breakpoint). Our call returns to
    the entry with the 4 args still pushed; that hit restores the stack, may
    inject the next entry, and finally lets the original call run."""
    def stop(self):
        esp, eip = reg("esp"), reg("eip")
        frame = state.get("frame")
        if frame is not None and esp == frame - 16:
            set_reg("esp", frame)
            esp = frame
            state["frame"] = None
        else:
            state["calls"] += 1
            if state["stage"] == "wait" and state["calls"] >= start_after:
                state["pending"] = list(SHOW); state["stage"] = "showing"
                emit("stage", stage="show", calls=state["calls"])
            elif state["stage"] == "release-ready":
                state["pending"] = list(RELEASE[:1]); state["stage"] = "releasing-top"
                emit("stage", stage="release-top", calls=state["calls"])
            elif state["stage"] == "release-bottom-ready":
                state["pending"] = list(RELEASE[1:]); state["stage"] = "releasing-bottom"
                emit("stage", stage="release-bottom", calls=state["calls"])
        if not state["pending"]:
            return False
        opcode, zone, number = state["pending"].pop(0)
        for offset, value in ((-4, 0), (-8, number), (-12, zone), (-16, opcode), (-20, eip)):
            write(esp + offset, value)
        set_reg("esp", esp - 20)
        state["frame"] = esp
        emit("enqueue", op=opcode, zone=zone, number=number, calls=state["calls"])
        return False

class Update(Probe):
    """0041F830(this): counter at +0x10, release flag at +0x18."""
    def stop(self):
        this = reg("ecx")
        counter = sread(this + 0x10)
        released = read(this + 0x18, 1)
        number = sread(this + 0x14)
        emit("update", this=this, number=number, counter=counter, released=released)
        objs = state["objects"]
        # Only indicators born after our 0A entries decide the next stage; the
        # demo can run chains of its own (they are still logged above).
        if this in objs or (state["stage"] != "wait" and counter == 0):
            objs[this] = (number, counter, released)
        if state["stage"] == "showing" and len(objs) >= 2 and all(c == 128 for (_, c, _) in objs.values()):
            state["held_since"] = state["held_since"] or time.time()
            if time.time() - state["held_since"] > 1.0:
                state["stage"] = "release-ready"
        if state["stage"] == "releasing-top" and any(n == 2 and c >= 192 for (n, c, _) in objs.values()):
            state["stage"] = "release-bottom-ready"
        if state["stage"] == "releasing-bottom" and all(c >= 192 for (_, c, _) in objs.values()):
            if state["done_at"] is None:
                state["done_at"] = time.time()
                emit("done", calls=state["calls"])
                gdb.post_event(lambda: (gdb.execute("detach"), gdb.execute("quit")))
        return False

class Draw(Probe):
    def stop(self):
        this = reg("ecx")
        counter = sread(this + 0x10)
        number = sread(this + 0x14)
        state["draws"] += 1
        if number == 1 and (counter % 16 == 4 or counter in (128, 132, 136, 140)):
            grab(f"draw-{state['draws']:04d}-n{number}-c{counter:03d}.png")
            emit("draw", this=this, number=number, counter=counter, draw=state["draws"])
        return False

probes = [Host(0x005b9170), Update(0x0041f830), Draw(0x0041f870)]
end
continue
quit
