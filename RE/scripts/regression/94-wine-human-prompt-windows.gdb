# 94 — V48: which native window each human prompt opens, in a live duel under Proton.
# Logs every prompt text set by 005BF800 (dlg id, or the composed string when the argument is a pointer) (k="t"),
# every window request 005BF9A0(type, arg) (k="w"), every entry to the generic prompt handler 0040BE00 with the
# head command (00A550A0/00A550A4) (k="g") and every enqueue 005B9170 of opcode 0xF5 (k="e").
# Drive the menus and the duel with scripts/proton_drive.py; pair the lines with its screenshots by time.
# Output: JSON lines in $YUGIRE_PROBE_OUT.
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os, time
out = open(os.environ.get("YUGIRE_PROBE_OUT", "/tmp/human-prompts.jsonl"), "a", buffering=1)
def reg(n): return int(gdb.parse_and_eval("$" + n)) & 0xffffffff
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
def text(a):
    raw = bytes(gdb.selected_inferior().read_memory(a, 160))
    return raw.split(b"\0", 1)[0].decode("latin1")
def emit(k, **f): out.write(json.dumps(dict(k=k, t=round(time.time(), 3), caller=read(reg("esp")), **f)) + "\n")
class Text(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005bf800", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        a = read(reg("esp") + 4)
        if a < 0x10000: emit("t", dlg=a)
        else: emit("t", s=text(a))
        return False
class Window(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005bf9a0", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        esp = reg("esp"); emit("w", type=read(esp + 4), arg=read(esp + 8))
        return False
class Generic(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x0040be00", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        emit("g", a=read(0x00a550a0), b=read(0x00a550a4))
        return False
class Enqueue(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9170", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        esp = reg("esp"); args = [read(esp + 4 * j) for j in range(1, 5)]
        if args[0] & 0xFFF == 0xF5: emit("e", args=args)
        return False
Text(); Window(); Generic(); Enqueue()
end
continue
quit
