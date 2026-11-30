# 86 — V35: native visual queue cadence under Proton.
# Logs every call of the visual dispatcher 005B9470 (the head command is in
# 00A550A0/00A550A4; it is called once per update until the handler releases)
# and every enqueue through 005B9170. Consecutive dispatches of the same
# command give its length in updates. Output: JSON lines in $YUGIRE_PROBE_OUT.
# Usage: scripts/proton_capture.sh scripts/regression/86-wine-visual-queue-trace.gdb 240
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os, time
out = open(os.environ.get("YUGIRE_PROBE_OUT", "/tmp/queue.jsonl"), "a", buffering=1)
def reg(n): return int(gdb.parse_and_eval("$" + n)) & 0xffffffff
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
n = [0]
class Dispatch(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9470", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        n[0] += 1
        out.write(json.dumps(dict(k="d", i=n[0], t=round(time.time(), 3), a=read(0x00a550a0), b=read(0x00a550a4),
                                  ret=f"{read(reg('esp')):08X}")) + "\n")
        return False
class Enqueue(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9170", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        esp = reg("esp")
        out.write(json.dumps(dict(k="e", i=n[0], t=round(time.time(), 3), ret=f"{read(esp):08X}",
                                  args=[read(esp + 4 * j) for j in range(1, 5)])) + "\n")
        return False
Dispatch(); Enqueue()
end
continue
quit
