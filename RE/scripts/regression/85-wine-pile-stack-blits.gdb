# 85 — V36: pile stack blits of the pile Draw 0043C980 under Proton.
# Logs, once per distinct (call site, pile location, count), the blit arguments
# at the four side/shadow call sites (destination x/y, source rect, alpha) and
# the pile location and count (x86 has 4 debug registers, so the shifted
# top-card centre is taken from the assembly at 0043CD2C instead).
# Usage: scripts/proton_capture.sh scripts/regression/85-wine-pile-stack-blits.gdb 120
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os
out = open(os.environ.get("YUGIRE_PROBE_OUT", "/tmp/stack.jsonl"), "a", buffering=1)
def reg(n): return int(gdb.parse_and_eval("$" + n)) & 0xffffffff
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
def sread(a):
    v = read(a); return v - (1 << 32) if v >> 31 else v
seen = set(); total = [0]
# call site -> (kind, number of stack args before the rect pointer)
SITES = {0x43cbad: "shadow-left?", 0x43cc0c: "side-left?", 0x43ccaa: "shadow-right?", 0x43cd0b: "side-right?"}
class Site(gdb.Breakpoint):
    def __init__(self, a): super().__init__(f"*{a:#x}", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True); self.a = a
    def stop(self):
        esi = reg("esi"); loc = read(esi + 0x24, 2); count = sread(esi + 0xb8)
        key = (self.a, loc, count)
        total[0] += 1
        if total[0] > 6000: gdb.post_event(lambda: (gdb.execute("detach"), gdb.execute("quit")))
        if key in seen: return False
        seen.add(key)
        esp = reg("esp"); args = [sread(esp + 4 * i) for i in range(8)]
        rects = {}
        for i, v in enumerate(args):
            if 0x10000 < (v & 0xffffffff) < 0x7fff0000 and (v & 0xffffffff) >> 20 == esp >> 20:
                try: rects[i] = [sread((v & 0xffffffff) + 4 * k) for k in range(4)]
                except gdb.MemoryError: pass
        out.write(json.dumps(dict(site=f"{self.a:08X}", kind=SITES[self.a], loc=loc, zone=(loc >> 1) & 0x1f,
                                  side=loc & 1, count=count, args=args, rects=rects)) + "\n")
        return False
for a in SITES: Site(a)
end
continue
quit
