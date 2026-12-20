"""Composition of variants W1-W5 determined by a rule from the requirements matrix (output: experiment/variants/W*.json).

  python3 experiment/extract_tests.py && python3 experiment/map_requirements.py > experiment/requirements-matrix.md
  python3 experiment/build_variants.py

Construction rule (the same for every variant):
  1. the variant contains all tests of its dominant levels,
  2. it is then supplemented with tests of the other levels only as far as needed to check all requirements
     that the full test suite (W0) checks. The supplement is chosen greedily: in every step the test that
     checks the most not yet checked requirements; on a tie the test of the level that comes earlier in the
     supplement order, then the test with fewer cases and the alphabetically earlier name.
Thanks to this all variants check the same scope of requirements and differ only in how tests are distributed between levels.
"""
import csv
import json
import os
import re
import sys
from collections import Counter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import EXP, LEVELS, ROOT  # noqa: E402

# dominant levels and the order in which supplementary tests are chosen
STRATEGIES = {
    'W1': (['unit', 'integration'], ['api', 'ui', 'e2e']),
    'W2': (['api'], ['unit', 'integration', 'ui', 'e2e']),
    'W3': (['ui', 'e2e'], ['api', 'integration', 'unit']),
    'W4': (['unit', 'integration', 'api', 'e2e'], ['ui']),
    'W5': (['api', 'ui'], ['unit', 'integration', 'e2e']),
}


def namespace_of(path, cache={}):
    if path not in cache:
        text = open(path, encoding='utf-8-sig').read()
        m = re.search(r'^\s*namespace\s+([\w.]+)', text, re.M)
        cls = os.path.splitext(os.path.basename(path))[0]
        if not m or not re.search(r'\bclass\s+' + re.escape(cls) + r'\b', text):
            sys.exit(f'Namespace or class {cls} not recognised in {path}')
        cache[path] = m.group(1)
    return cache[path]


def test_id(row):
    """Identifier as in the detection matrix and in variant.py."""
    if row['level'] in ('ui', 'e2e'):
        return f"{row['file']} › {row['name']}"
    path = os.path.join(ROOT, 'Tests', row['file'])
    cls = os.path.splitext(os.path.basename(row['file']))[0]
    return f"{namespace_of(path)}.{cls}.{row['name']}"


def load():
    rows = list(csv.DictReader(open(os.path.join(EXP, 'tests-requirements.csv'), encoding='utf-8')))
    tests = {}
    for r in rows:
        tid = test_id(r)
        t = tests.setdefault(tid, {'level': r['level'], 'cases': 0, 'reqs': set()})
        t['cases'] += int(r['cases'])
        t['reqs'] |= set(r['reqs'].split())
    return tests


def build(tests, dominant, order):
    chosen = {t for t, x in tests.items() if x['level'] in dominant}
    target = set().union(*(x['reqs'] for x in tests.values()))
    covered = set().union(*(tests[t]['reqs'] for t in chosen)) if chosen else set()
    pool = [t for t, x in tests.items() if x['level'] in order]
    while covered < target:
        best = max(pool, key=lambda t: (len(tests[t]['reqs'] - covered),
                                         -order.index(tests[t]['level']), -tests[t]['cases'],
                                         [-ord(c) for c in t]))
        if not tests[best]['reqs'] - covered:
            sys.exit('Not all requirements can be covered: ' + ', '.join(sorted(target - covered)))
        chosen.add(best)
        covered |= tests[best]['reqs']
    return chosen, covered, target


def main():
    tests = load()
    out_dir = os.path.join(EXP, 'variants')
    os.makedirs(out_dir, exist_ok=True)
    summary = ['| Variant | ' + ' | '.join(LEVELS) + ' | Total | Requirements |', '|---' * (len(LEVELS) + 3) + '|']
    all_counts = Counter(x['level'] for x in tests.values())
    summary.append('| W0 | ' + ' | '.join(str(all_counts[l]) for l in LEVELS) + f' | {len(tests)} | 20/20 |')
    for name, (dominant, order) in STRATEGIES.items():
        chosen, covered, target = build(tests, dominant, order)
        by_level = {l: sorted(t for t in chosen if tests[t]['level'] == l) for l in LEVELS}
        extra = {l: v for l, v in by_level.items() if l not in dominant and v}
        # "*" = the whole level (selected by the level filter, without listing the tests)
        listed = {l: ('*' if l in dominant else v) for l, v in by_level.items()}
        json.dump({'variant': name, 'dominant_levels': dominant, 'supplement_order': order, 'tests': listed},
                  open(os.path.join(out_dir, f'{name}.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
        c = Counter(tests[t]['level'] for t in chosen)
        summary.append(f'| {name} | ' + ' | '.join(str(c[l]) for l in LEVELS) +
                       f' | {len(chosen)} | {len(covered)}/{len(target)} |')
        for l, v in extra.items():
            for t in v:
                print(f'{name} supplement [{l}]: {t}  ->  {" ".join(sorted(tests[t]["reqs"]))}')
    open(os.path.join(out_dir, 'variant-composition.md'), 'w', encoding='utf-8').write(
        '# Composition of the variants (number of test methods)\n\n' + '\n'.join(summary) + '\n')
    print('\n'.join(summary))


if __name__ == '__main__':
    main()
