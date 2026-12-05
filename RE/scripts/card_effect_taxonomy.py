#!/usr/bin/env python3
"""C01: classify local DAT descriptions; never persist the descriptions."""
import argparse
from collections import Counter
import json
from pathlib import Path
import re
import subprocess

from card_playability import read_callbacks, read_manifest

ROOT = Path(__file__).resolve().parents[1]
MONSTER_SUBTYPES = {'Normal', 'Effect', 'Fusion', 'Ritual', 'EffectOrUnknown'}
FAMILIES = {
    'draw': r'\bdraw\b', 'destroy': r'\bdestroy(?:ed|s)?\b',
    'flip': r'\bflip\b', 'graveyard': r'\bgraveyard\b',
    'negation': r'\bnegat\w*\b', 'stat-change': r'\b(?:atk|def|attack points|defense points)\b',
    'search': r'\b(?:search|select|choose)\b.*\bdeck\b|\bfrom (?:your|the) deck\b',
    'return': r'\breturn\w*\b', 'position': r'\b(?:battle|attack|defense) position\b',
    'damage': r'\b(?:damage|inflict\w*)\b', 'heal': r'\b(?:increase|recover|gain|restore)\w*\b.*\blife points\b',
    'discard': r'\bdiscard\w*\b', 'banish': r'\b(?:remove\w* from (?:the )?(?:play|game)|banish\w*)\b',
    'summon': r'\bsummon\w*\b', 'control': r'\bcontrol\b', 'equip': r'\bequip\w*\b',
    'random': r'\b(?:random\w*|coin|dice)\b', 'restriction': r'\b(?:cannot|can not|may not)\b',
}
RESPONSE = r'\b(?:when|whenever|during|each time|if|unless|until|after|before|chain|activate|activation|negat\w*|counter|flip|phase|pay|tribute|discard|select|choose|target|random\w*|coin|dice|equip\w*|cannot|can not)\b'
# Full-text allowlist, not a keyword heuristic: no additional clause may pass.
SIMPLE = {
    'damage': r'(?:inflict|deal) [0-9]+ (?:points? of )?damage to (?:your opponent(?:\'s life points)?|the opponent(?:\'s life points)?)',
    'heal': r'(?:increase|recover|restore) your life points by [0-9]+(?: points)?|gain [0-9]+ life points',
    'draw': r'draw (?:[0-9]+|one|two|three) cards?(?: from your deck)?',
}


def classify(description, kind):
    text = ' '.join(description.lower().replace('’', "'").split())
    families = sorted(name for name, pattern in FAMILIES.items() if re.search(pattern, text))
    if kind == 'Normal':
        return [], 'not-applicable'
    if not text or kind == 'Other':
        return families, 'review'
    if kind in ('Trap', 'Fusion', 'Ritual') or re.search(RESPONSE, text):
        return families, 'queue-or-response'
    if kind == 'Spell':
        for name, pattern in SIMPLE.items():
            if re.fullmatch('(?:' + pattern + r')\.?', text):
                return [name], 'trivial-candidate'
    return families, 'review'


def build(extracted, subtypes, callbacks, tracked):
    rows, seen = [], set()
    for card in extracted['cards']:
        if not card['pack'] & 7:
            continue
        idx, rid, code = (card[k] for k in ('internalIndex', 'resourceId', 'classCode'))
        if idx in seen:
            raise ValueError('Duplicate internal index')
        seen.add(idx)
        kind = subtypes.get(str(rid), 'EffectOrUnknown') if 1 <= code <= 20 else {21: 'Trap', 22: 'Spell'}.get(code, 'Other')
        families, route = classify(card['description'], kind)
        rows.append(dict(internalIndex=idx, resourceId=rid, packMask=card['pack'], kind=kind,
                         families=families, route=route, callbackProfile=callbacks.get(rid),
                         currentStatus=tracked.get(rid, 'Pending')))
    rows.sort(key=lambda r: r['internalIndex'])
    return dict(schemaVersion=1, fingerprints=extracted['fingerprints'], packSha256=extracted['packSha256'],
                routes=dict(Counter(r['route'] for r in rows)), cards=rows)


def verify_reference(result, reference):
    if reference['schemaVersion'] != 1 or reference['fields'] != ['resourceId', 'packMask', 'kindCode']:
        raise ValueError('Unsupported pack reference format')
    if result['fingerprints']['datSha256'] != reference['datSha256']:
        raise ValueError('Local DAT fingerprint differs from the pack reference')

    expected = Counter((rid, pack, reference['kinds'][str(code)])
                       for rid, pack, code in reference['cards'])
    observed = Counter(
        (row['resourceId'], row['packMask'], 'Monster' if row['kind'] in MONSTER_SUBTYPES else row['kind'])
        for row in result['cards'])
    if expected != observed:
        raise ValueError(f'Pack reference differs: {sum((expected - observed).values())} missing and '
                         f'{sum((observed - expected).values())} unexpected records')


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--dat', type=Path, required=True)
    p.add_argument('--output', type=Path, default=ROOT.parent / 'scratch/card-taxonomy.json')
    p.add_argument('--verify-reference', action='store_true',
                   help='Check the DAT fingerprint and pack entries against the repository inventory')
    a = p.parse_args()
    if not a.dat.is_file():
        p.error('Local DAT unavailable')
    project = str(ROOT.parent / 'src/Joey.Coverage')
    subprocess.run(['dotnet', 'build', project, '-c', 'Release'], cwd=ROOT, check=True)
    # Raw descriptions travel only via a private in-memory pipe; never log stdout.
    proc = subprocess.run(['dotnet', 'run', '--project', project, '-c', 'Release', '--no-build', '--',
                           str(a.dat.resolve()), '--taxonomy-input'], cwd=ROOT, stdout=subprocess.PIPE, check=True)
    try:
        extracted = json.loads(proc.stdout)
    except (ValueError, UnicodeError):
        raise SystemExit('Invalid local taxonomy input; no raw output logged') from None
    def read(path):
        # The card catalogue files belong to the application docs, outside RE/.
        return json.loads((ROOT.parent / path).read_text(encoding='utf-8'))
    subtypes = read('docs/cards/monster-subtypes.json')['subtypes']
    callbacks = read_callbacks(ROOT / 'docs/evidence/card-callback-catalog.json')
    tracked = {rid: group['status'] for rid, group in read_manifest(ROOT.parent / 'docs/cards/playability-manifest.json').items()}
    result = build(extracted, subtypes, callbacks, tracked)
    if a.verify_reference:
        try:
            verify_reference(result, read('docs/cards/pack-index.json'))
        except ValueError as error:
            p.error(str(error))
    a.output.parent.mkdir(parents=True, exist_ok=True)
    a.output.write_text(json.dumps(result, indent=2, sort_keys=True) + '\n', encoding='utf-8')
    print(f"Classified {len(result['cards'])} pack entries: {result['routes']}")


if __name__ == '__main__':
    main()
