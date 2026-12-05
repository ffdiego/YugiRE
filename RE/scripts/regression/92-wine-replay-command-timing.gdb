# 92 — timing of the original's command queue while it plays a replay (Replay Mode), under Proton.
# Logs every change of the head command (00A550A0/00A550A4) seen by the dispatcher 005B9470 with
# wall-clock time, and every enqueue (005B9170). No screenshots (see 89 for those).
# Output: JSON lines in $YUGIRE_PROBE_OUT. Drive the menu with scripts/native_replay_play.py.
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os, time
out = open(os.environ.get("YUGIRE_PROBE_OUT", "/tmp/replay-timing.jsonl"), "a", buffering=1)
def reg(n): return int(gdb.parse_and_eval("$" + n)) & 0xffffffff
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
state = dict(n=0, last=None)
class Dispatch(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9470", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        state["n"] += 1
        key = (read(0x00a550a0), read(0x00a550a4))
        if key != state["last"]:
            state["last"] = key
            out.write(json.dumps(dict(k="d", i=state["n"], t=round(time.time(), 3), a=key[0], b=key[1], s=read(0x005eb618))) + "\n")
        return False
class Enqueue(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9170", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        esp = reg("esp")
        out.write(json.dumps(dict(k="e", i=state["n"], t=round(time.time(), 3),
                                  args=[read(esp + 4 * j) for j in range(1, 5)])) + "\n")
        return False
Dispatch(); Enqueue()
end
continue
quit
