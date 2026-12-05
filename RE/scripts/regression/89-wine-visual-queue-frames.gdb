# 89 — native visual queue order with a screenshot at each command change, under Proton.
# Like 86, but logs only transitions of the head command (00A550A0/00A550A4) seen by
# the dispatcher 005B9470, with the update index, plus every enqueue (005B9170).
# A screenshot is saved at each transition (it shows the previous presented frame).
# Used to read the order of a battle destruction (attack, damage, break, travel).
# Output: JSON lines in $YUGIRE_PROBE_OUT, PNGs in frames/ next to it.
# Usage: scripts/proton_capture.sh scripts/regression/89-wine-visual-queue-frames.gdb 300
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os, time
out_path = os.environ.get("YUGIRE_PROBE_OUT", "/tmp/queue-frames.jsonl")
frames = os.path.join(os.path.dirname(out_path), "frames"); os.makedirs(frames, exist_ok=True)
out = open(out_path, "a", buffering=1)
def reg(n): return int(gdb.parse_and_eval("$" + n)) & 0xffffffff
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
def grab(name):
    try:
        from PIL import ImageGrab
        ImageGrab.grab().convert("RGB").save(os.path.join(frames, name))
    except Exception as error:
        out.write(json.dumps(dict(k="grab-error", error=str(error))) + "\n")
state = dict(n=0, last=None)
class Dispatch(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9470", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        state["n"] += 1
        key = (read(0x00a550a0), read(0x00a550a4))
        if key != state["last"]:
            state["last"] = key
            n = state["n"]
            out.write(json.dumps(dict(k="d", i=n, t=round(time.time(), 3), a=key[0], b=key[1])) + "\n")
            grab(f"{n:06d}-{key[0] & 0xfff:03X}.png")
        return False
class Enqueue(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9170", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        esp = reg("esp")
        out.write(json.dumps(dict(k="e", i=state["n"], ret=f"{read(esp):08X}",
                                  args=[read(esp + 4 * j) for j in range(1, 5)])) + "\n")
        return False
Dispatch(); Enqueue()
end
continue
quit
