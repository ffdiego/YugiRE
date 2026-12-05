# 80 — C06: native "activate a card?" prompt events under Proton.
# Logs every prompt-event queue entry (FUN_005B9170, opcode 0xA9-0xCB) and every
# entry to the prompt builder (FUN_0040BE00) with the active queue entry.
# Output: JSON lines in $YUGIRE_PROBE_OUT (default /tmp/prompt-events.jsonl).
set confirm off
set pagination off
set debuginfod enabled off
python
import gdb, json, os

out = open(os.environ.get("YUGIRE_PROBE_OUT", "/tmp/prompt-events.jsonl"), "a", buffering=1)

def reg(name):
    return int(gdb.parse_and_eval("$" + name)) & 0xffffffff

def read(address, size=4):
    return int.from_bytes(gdb.selected_inferior().read_memory(address, size), "little")

def arguments(n):
    return [read(reg("esp") + 4 * i) for i in range(1, n + 1)]

def emit(kind, **fields):
    out.write(json.dumps(dict(kind=kind, caller=read(reg("esp")), **fields)) + "\n")

class Probe(gdb.Breakpoint):
    def __init__(self, address):
        super().__init__(f"*{address:#x}", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)

class Enqueue(Probe):
    def stop(self):
        opcode, a, b, c = arguments(4)
        code = opcode & 0xfff
        if 0xa9 <= code <= 0xcb:
            emit("enqueue", opcode=code, side=(opcode >> 15) & 1, flags=opcode & 0xf000,
                 a=a & 0xffffffff, b=b & 0xffff, c=c & 0xffff)
        return False

class Prompt(Probe):
    def stop(self):
        entry, args, state = read(0x00a550a0), read(0x00a550a4), read(0x00a558ac)
        emit("prompt", entry_opcode=entry & 0xfff, request_type=entry >> 16,
             message=args & 0xffff, arg=args >> 16, builds=(state & 0x7f) == 0,
             event_range=0xa9 <= (args & 0xffff) <= 0xcb)
        return False

probes = [Enqueue(0x005b9170), Prompt(0x0040be00)]
end
continue
detach
quit
