# 91 — native order of a "when this card inflicts battle damage" effect, under Proton.
# In the CPU x CPU demo, up to three calls of 00578540 (battle damage: enqueues 043 and,
# for 0x20A/0x71/0xDB/0x530/0x5E7, registers the card's damage event via 005BA490)
# between monsters with damage > 0 get the checked card's word (param_3 + 2) replaced
# by the internal index of YUGIRE_DAMAGE_CARD (default 0x71, White Magical Hat: random
# discard). The word is an internal index: 004022E0 maps it to the resource ID through
# data/bin/CARD_ID.bin (table object 005F2448, data at [+8], +4 when byte [+0x24]). From then on,
# every visual queue transition (005B9470) is logged with a screenshot, for
# YUGIRE_AFTER updates (default 400), to read whether the effect resolves before or
# after the battle explosion (07C). Every update of the YUGIRE_EVERY opcodes (default
# 021) is also captured, named <update>-<op>-<handler counter>.png.
# Output: JSON lines in $YUGIRE_PROBE_OUT, PNGs in frames/ next to it.
# Usage: scripts/proton_capture.sh scripts/regression/91-wine-battle-damage-effect-order.gdb 330
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os
out_path = os.environ.get("YUGIRE_PROBE_OUT", "/tmp/damage-effect.jsonl")
frames = os.path.join(os.path.dirname(out_path), "frames"); os.makedirs(frames, exist_ok=True)
out = open(out_path, "a", buffering=1)
card = int(os.environ.get("YUGIRE_DAMAGE_CARD", "0x71"), 0)
after = int(os.environ.get("YUGIRE_AFTER", "600"))
# Opcodes whose every update is also captured (default: the 021 hand roulette).
every = {int(x, 16) for x in os.environ.get("YUGIRE_EVERY", "021").split(",") if x}
limit = int(os.environ.get("YUGIRE_PATCHES", "3"))
def reg(n): return int(gdb.parse_and_eval("$" + n)) & 0xffffffff
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
def write(a, v, s): gdb.selected_inferior().write_memory(a, (v & ((1 << 8 * s) - 1)).to_bytes(s, "little"))
def grab(name):
    try:
        from PIL import ImageGrab
        ImageGrab.grab().convert("RGB").save(os.path.join(frames, name))
    except Exception as error:
        out.write(json.dumps(dict(k="grab-error", error=str(error))) + "\n")
def card_index(resource):
    base = read(0x005f2448 + 8) + (4 if read(0x005f2448 + 0x24, 1) else 0)
    for i in range(0x45c):
        if read(base + 2 * i, 2) == resource: return i
    raise gdb.GdbError(f"resource {resource:#x} not in CARD_ID.bin")
state = dict(armed=False, n=0, start=None, last=None, patches=0)
class Damage(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x00578540", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        esp = reg("esp")
        side, amount, p3, p4 = (read(esp + 4 * j) for j in range(1, 5))
        out.write(json.dumps(dict(k="damage", i=state["n"], side=side, amount=amount,
                                  card=read(p3 + 2, 2), other=read(p4 + 2, 2), patches=state["patches"])) + "\n")
        # param_3 is the card whose ID 00578540 checks; only monster battles (param_4 set).
        if amount > 0 and read(p4 + 2, 2) & 0xFFF and state["patches"] < limit:
            old = read(p3 + 2, 2)
            write(p3 + 2, (old & 0xF000) | card_index(card), 2)
            state["patches"] += 1
            state.update(armed=True, start=state["n"])
            out.write(json.dumps(dict(k="patched", old=old, new=read(p3 + 2, 2))) + "\n")
        return False
class Registered(gdb.Breakpoint):
    """00578682: the ID matched and the damage event is being registered (005BA490)."""
    def __init__(self): super().__init__("*0x00578682", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        out.write(json.dumps(dict(k="registered", i=state["n"])) + "\n")
        return False
class Dispatch(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9470", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        state["n"] += 1
        if not state["armed"] or state["n"] - state["start"] > after: return False
        key = (read(0x00a550a0), read(0x00a550a4))
        if key[0] & 0xfff in every:
            grab(f"{state['n']:06d}-{key[0] & 0xfff:03X}-{read(0x00a558ac) & 0x7f:02d}.png")
        if key != state["last"]:
            state["last"] = key
            out.write(json.dumps(dict(k="d", i=state["n"], a=key[0], b=key[1])) + "\n")
            grab(f"{state['n']:06d}-{key[0] & 0xfff:03X}.png")
        return False
class Enqueue(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9170", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        if not state["armed"] or state["n"] - state["start"] > after: return False
        esp = reg("esp")
        out.write(json.dumps(dict(k="e", i=state["n"], ret=f"{read(esp):08X}",
                                  args=[read(esp + 4 * j) for j in range(1, 5)])) + "\n")
        return False
Damage(); Registered(); Dispatch(); Enqueue()
end
continue
quit
