# 88 — V36: which pile position the card travels use under Proton.
# 0045C140(side, region, index) returns the travel/effect position of a region.
# For the Graveyard (0x0E) a nonzero index gives the pile top shifted by the step
# 0043C870 stores in 005F32E0[side] (x +/- step, y - step); index 0 gives the
# tabled centre (0045C280). The Deck (0x0D) does the opposite (index 0 shifted).
# Logs each distinct (caller, region, index) with its first step, side and result,
# and a count per key every 30 s. Output: JSON lines in $YUGIRE_PROBE_OUT.
# Usage: scripts/proton_capture.sh scripts/regression/88-wine-pile-travel-destination.gdb 300
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os, time
out = open(os.environ.get("YUGIRE_PROBE_OUT", "/tmp/pile-travel.jsonl"), "a", buffering=1)
def reg(n): return int(gdb.parse_and_eval("$" + n)) & 0xffffffff
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
def sread(a): v = read(a); return v - (1 << 32) if v >> 31 else v
seen = {}
last = [time.time()]
class Entry(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x0045c140", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        esp = reg("esp")
        side, region, index = read(esp + 4), read(esp + 8), sread(esp + 12)
        if region not in (0x0D, 0x0E): return False
        caller = read(esp)
        key = (caller, region, index)
        seen[key] = seen.get(key, 0) + 1
        if seen[key] == 1:
            step = {0x0D: sread(0x005F32D8 + 4 * (side & 1)), 0x0E: sread(0x005F32E0 + 4 * (side & 1))}[region]
            # Walk one frame up for the producer of the request.
            ebp = reg("ebp")
            out.write(json.dumps(dict(k="first", caller=f"{caller:08X}", region=region, index=index, side=side,
                                      step=step, view=read(0x00a54e5c) & 1, up=f"{read(esp + 0x20):08X}")) + "\n")
        if time.time() - last[0] > 30:
            last[0] = time.time()
            out.write(json.dumps(dict(k="counts", c={f"{c:08X}/{r:X}/{i}": v for (c, r, i), v in seen.items()})) + "\n")
        return False
Entry()
end
continue
quit
