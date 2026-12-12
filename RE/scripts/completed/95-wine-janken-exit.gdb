# V51: which janken exit runs offline, and whether slot 2 is darkened before Duel Start.
# Attach before the rock-paper-scissors result; finishes at the first Duel Start Draw (00451980).
set confirm off
set pagination off
set debuginfod enabled off
python
import gdb

events = []

def reg(name):
    return int(gdb.parse_and_eval("$" + name)) & 0xffffffff

def read(address, size=4):
    return int.from_bytes(gdb.selected_inferior().read_memory(address, size), "little")

class Probe(gdb.Breakpoint):
    def __init__(self, address):
        super().__init__(f"*{address:#x}", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)

class Transition(Probe):
    # 0055D4F0(type, step, start, end), thiscall on game + 0x38C.
    def stop(self):
        sp = reg("esp")
        events.append(f"transition caller={read(sp):#010x} type={read(sp + 4):#x} step={read(sp + 8):#x} "
                      f"start={read(sp + 12):#x} end={read(sp + 16):#x} manager={reg('ecx'):#010x}")
        print(events[-1], flush=True)
        return False

class Darken(Probe):
    # 004F64E0(level, rect), thiscall on the surface.
    def stop(self):
        sp = reg("esp")
        events.append(f"darken caller={read(sp):#010x} level={read(sp + 4):#x} surface={reg('ecx'):#010x}")
        print(events[-1], flush=True)
        return False

class DuelStart(Probe):
    def stop(self):
        game = read(0x005f2fb8)
        slot2 = read(game + 0x3b4)
        events.append(f"duel start draw counter={read(reg('ecx') + 0x10):#x} slot2={slot2:#010x}")
        print(events[-1], flush=True)
        return True

Transition(0x0055d4f0)
Darken(0x004f64e0)
DuelStart(0x00451980)
end
continue
python
print("--- summary ---")
for line in events:
    print(line)
end
