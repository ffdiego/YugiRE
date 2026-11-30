# 87 — V35: frames around native activations (visual opcode 72) under Proton.
# At every visual dispatch (005B9470) it records the head command; from the
# update before an opcode-72 command until 80 updates later it saves one
# screenshot per update (each shows the previously presented frame).
# Output: JSON lines in $YUGIRE_PROBE_OUT, PNGs in frames/.
# Usage: scripts/proton_capture.sh scripts/regression/87-wine-activation-frames.gdb 240
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os, time
out_path = os.environ.get("YUGIRE_PROBE_OUT", "/tmp/act.jsonl")
frames = os.path.join(os.path.dirname(out_path), "frames"); os.makedirs(frames, exist_ok=True)
out = open(out_path, "a", buffering=1)
limit = int(os.environ.get("YUGIRE_ACTIVATIONS", "4"))
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
def grab(name):
    try:
        from PIL import ImageGrab
        ImageGrab.grab().convert("RGB").save(os.path.join(frames, name))
    except Exception as e: out.write(json.dumps(dict(k="grab-error", e=str(e))) + "\n")
st = dict(n=0, left=0, act=0, prev=None)
class Dispatch(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9470", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        st["n"] += 1
        a, b = read(0x00a550a0), read(0x00a550a4)
        if (a & 0xfff) == 0x72 and st["left"] == 0 and st["prev"] != (a, b):
            st["act"] += 1; st["left"] = 80
            if st["act"] > limit:
                gdb.post_event(lambda: (gdb.execute("detach"), gdb.execute("quit")))
                return False
        st["prev"] = (a, b)
        if st["left"] > 0:
            st["left"] -= 1
            name = f"a{st['act']}-{80 - st['left']:03d}-op{a & 0xfff:02X}.png"
            grab(name)
            out.write(json.dumps(dict(k="d", act=st["act"], i=st["n"], a=a, b=b, frame=name, t=round(time.time(), 3))) + "\n")
        return False
Dispatch()
end
continue
quit
