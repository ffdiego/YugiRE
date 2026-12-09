#!/usr/bin/env python3
"""Force the next draws of the original Joey running under Proton (scenario setup for native captures).

Usage:
  native_force_cards.py PID show
  native_force_cards.py PID top SIDE CARD [CARD ...]       # deck positions 0, 1, ... = the next draws of SIDE
  native_force_cards.py PID deck SIDE POS CARD [POS CARD ...]
  native_force_cards.py PID set SIDE SLOT CARD [SLOT CARD ...]   # hand array; see the caveat below
  native_force_cards.py find TEXT                          # look a card up in scratch/allcards.txt

PID is the joey_pc.exe process (pgrep -f joey_pc.exe) of a scripts/proton_capture.sh session. CARD is the internal
card index (the `idx` column of scratch/allcards.txt), not the resource ID; `find` prints both.

Layout (joey_pc.exe db8fe7b7…, VA; Wine maps the image at its preferred base 0x400000):
- player block 0x00A55D64 + side*0xD44: LP uint16 at +0, hand count byte at +4;
- hand array 0x00A56434 + side*0xD44: one uint32 per card, `instance << 24 | side << 12 | index` (low 12 bits =
  internal card index; the upper bits are kept so the card keeps its instance);
- deck count: high byte of the word at 0x00A55D68 + side*0xD44; deck array 0x00A56574 + side*0xD44, element 0 is the
  next draw (00569010 pops it, 0056CEF0 appends it to the hand).

Only the index bits are rewritten. Write the DECK, not the hand: the on-screen hand keeps its own copy of each card
once drawn, and clicking it acts on that copy (a rewritten hand word is ignored and the shown card is used). A card
written at deck position 0 arrives with the next draw like a normal card. Stack both sides (`top 0 ...` and
`top 1 ...`) so the CPU draws harmless cards and cannot spoil the scenario. Writes go through /proc/PID/mem, which
needs the same user and ptrace access (ptrace_scope 0, as proton_capture.sh already requires). Use only on
disposable sessions: the original files are never touched, only the running process's memory.
See RE/docs/research/native-scenario-forcing-2026-12-09.md.
"""
import pathlib
import re
import struct
import sys

PLAYER, HAND, DECK, STRIDE = 0x00A55D64, 0x00A56434, 0x00A56574, 0xD44
CARDS = pathlib.Path(__file__).resolve().parents[2] / "scratch" / "allcards.txt"


def hand(mem, side):
    mem.seek(PLAYER + side * STRIDE + 4)
    count = mem.read(1)[0]
    mem.seek(HAND + side * STRIDE)
    return list(struct.unpack(f"<{count}I", mem.read(4 * count)))


def deck(mem, side):
    mem.seek(PLAYER + side * STRIDE + 4)
    count = struct.unpack("<H", mem.read(2))[0] >> 8
    mem.seek(DECK + side * STRIDE)
    return list(struct.unpack(f"<{count}I", mem.read(4 * count)))


def write(mem, command, side, pairs):
    base = (HAND if command == "set" else DECK) + side * STRIDE
    words = hand(mem, side) if command == "set" else deck(mem, side)
    for slot, card in pairs:
        if not 0 <= slot < len(words) or not 0 < card <= 0xFFF:
            raise SystemExit(f"bad slot {slot} or card {card} (has {len(words)})")
        word = words[slot] & ~0xFFF | card
        mem.seek(base + 4 * slot)
        mem.write(struct.pack("<I", word))
        print(f"{command} side {side} slot {slot}: {words[slot] & 0xFFF} -> {card} ({word:#010x})")


def main():
    if len(sys.argv) >= 3 and sys.argv[1] == "find":
        pattern = re.compile(" ".join(sys.argv[2:]), re.I)
        for line in CARDS.read_text(encoding="utf-8").splitlines():
            if pattern.search(line):
                print(line)
        return
    if len(sys.argv) < 3:
        raise SystemExit(__doc__)
    pid, command = int(sys.argv[1]), sys.argv[2]
    with open(f"/proc/{pid}/mem", "r+b", buffering=0) as mem:
        if command == "show":
            for side in (0, 1):
                words = hand(mem, side)
                print(side, "hand", [f"{w & 0xFFF}({w:#010x})" for w in words])
                print(side, "deck top", [w & 0xFFF for w in deck(mem, side)[:5]])
            return
        if command not in ("set", "deck", "top"):
            raise SystemExit(__doc__)
        side, args = int(sys.argv[3]), [int(a) for a in sys.argv[4:]]
        if command == "top":
            write(mem, "deck", side, list(enumerate(args)))
        else:
            write(mem, command, side, list(zip(args[::2], args[1::2])))


if __name__ == "__main__":
    main()
