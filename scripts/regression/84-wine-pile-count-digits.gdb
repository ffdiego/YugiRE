# 84 — V36: callers and stack arguments of the digit writers 004803C0 / 004806F0 under Proton.
# Logs each distinct (caller, first four args) once. The pile Draw 0043C980 returns to
# 0043D084 with (target, right edge, top, count, 0, advance 7).
# Usage: scripts/proton_capture.sh scripts/regression/84-wine-pile-count-digits.gdb 120
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os
out = open(os.environ.get("YUGIRE_PROBE_OUT", "/tmp/digits.jsonl"), "a", buffering=1)
def reg(n): return int(gdb.parse_and_eval("$" + n)) & 0xffffffff
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
def sread(a):
    v = read(a); return v - (1 << 32) if v >> 31 else v
seen = {}; total = [0]
class Digits(gdb.Breakpoint):
    def __init__(self, a): super().__init__(f"*{a:#x}", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True); self.a = a
    def stop(self):
        esp = reg("esp"); ret = read(esp); args = [sread(esp + 4 * i) for i in range(1, 9)]
        key = (self.a, ret, tuple(args[:4]))
        total[0] += 1
        if key not in seen:
            seen[key] = 1
            out.write(json.dumps(dict(fn=f"{self.a:08X}", ret=f"{ret:08X}", ecx=f"{reg('ecx'):08X}", args=args)) + "\n")
        if total[0] > 20000:
            gdb.post_event(lambda: (gdb.execute("detach"), gdb.execute("quit")))
        return False
Digits(0x004803c0); Digits(0x004806f0)
end
continue
quit
