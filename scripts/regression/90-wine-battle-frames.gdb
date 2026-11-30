# 90 — native battle timeline frame by frame, under Proton.
# From each attack declaration (visual opcode 033) until the queue returns to the
# phase/idle commands (00C after 031), saves one screenshot per update of the visual
# dispatcher 005B9470 (it shows the previous presented frame) and logs the head command.
# Stops after YUGIRE_BATTLES battles (default 3).
# Output: JSON lines in $YUGIRE_PROBE_OUT, PNGs in battle-N/ next to it.
# Usage: scripts/proton_capture.sh scripts/regression/90-wine-battle-frames.gdb 330
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os
out_path = os.environ.get("YUGIRE_PROBE_OUT", "/tmp/battle-frames.jsonl")
base = os.path.dirname(out_path)
out = open(out_path, "a", buffering=1)
limit = int(os.environ.get("YUGIRE_BATTLES", "3"))
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
def grab(path):
    try:
        from PIL import ImageGrab
        ImageGrab.grab().convert("RGB").save(path)
    except Exception as error:
        out.write(json.dumps(dict(k="grab-error", error=str(error))) + "\n")
state = dict(n=0, battle=0, recording=False, seen31=False, frame=0)
class Dispatch(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9470", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        state["n"] += 1
        a, b = read(0x00a550a0), read(0x00a550a4)
        op = a & 0xfff
        if not state["recording"] and op == 0x033 and state["battle"] < limit:
            state.update(recording=True, seen31=False, frame=0, battle=state["battle"] + 1)
            os.makedirs(os.path.join(base, f"battle-{state['battle']}"), exist_ok=True)
        if not state["recording"]: return False
        if op == 0x031: state["seen31"] = True
        if state["seen31"] and op == 0x00C and state["frame"] > 0:
            out.write(json.dumps(dict(k="end", battle=state["battle"], i=state["n"])) + "\n")
            state["recording"] = False
            return False
        state["frame"] += 1
        out.write(json.dumps(dict(k="f", battle=state["battle"], f=state["frame"], i=state["n"], a=a, b=b)) + "\n")
        grab(os.path.join(base, f"battle-{state['battle']}", f"{state['frame']:04d}-{op:03X}.png"))
        return False
Dispatch()
end
continue
quit
