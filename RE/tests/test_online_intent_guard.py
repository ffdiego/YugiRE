"""O04 guard: every move a participant makes goes through Duel.Submit.

In an online match the App plays on a mirror duel. Duel.Submit raises IntentAdmitted, which is how the
move reaches the server; a producer called directly would change the mirror without telling the server,
and the client would desync at the next settled check. The CPU and the App therefore never call a public
producer themselves. The laboratory console (DuelConsoleScreen, Joey.Core/Console) is exempt: it has no
online mode and drives lab edits.
"""
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
PRODUCER_CALL = re.compile(
    r"\.(TryQueue\w*|TrySubmit\w*|TryDecline\w*|TryBegin\w*|BeginFusionGate|CancelFusionSummon|SubmitDecision)\s*\(")
EXEMPT = {"DuelConsoleScreen.cs"}


def direct_calls(paths):
    found = []
    for path in paths:
        if path.name in EXEMPT:
            continue
        for number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
            code = line.split("//", 1)[0]
            if PRODUCER_CALL.search(code):
                found.append(f"{path.relative_to(ROOT)}:{number}: {line.strip()}")
    return found


class OnlineIntentGuardTests(unittest.TestCase):
    def test_app_moves_go_through_submit(self):
        self.assertEqual(direct_calls(sorted((p for p in (ROOT / "src/Joey.App").rglob("*.cs") if not {"bin", "obj"} & set(p.parts)))), [])

    def test_cpu_moves_go_through_submit(self):
        self.assertEqual(direct_calls([ROOT / "src/Joey.Core/Cpu/CpuDuelController.cs"]), [])

    def test_guard_sees_a_direct_call(self):
        self.assertTrue(PRODUCER_CALL.search("duel.TryQueueEndTurn(out message);"))
        self.assertTrue(PRODUCER_CALL.search("queue.SubmitDecision(id, answer);"))
        self.assertFalse(PRODUCER_CALL.search("duel.Submit(new EndTurnIntent(), out message);"))


if __name__ == "__main__":
    unittest.main()
