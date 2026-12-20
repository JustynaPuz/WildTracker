"""Test x defect detection matrix and its summary (from the results of detection.py).

  python3 experiment/detection_matrix.py

Rules:
  * a test is stable if it passed in all runs of the code without a defect;
    unstable tests are excluded from the matrix (listed in the summary),
  * a test detects a defect if it is stable and failed in all runs with that defect
    (a skipped or not executed test does not detect a defect),
  * effectiveness of a variant E(S) = number of defects detected by at least one test of the variant / number of defects.

Results in experiment/results/:
  detection-matrix.csv   rows: tests (identifier, level, median time), columns: defects, 0/1
  test-times.json        median time of every test from the baseline runs
  detection.json         for every defect: the tests and levels that detected it
  detection-summary.md
"""
import csv
import json
import os
import statistics
import sys
from collections import Counter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import EXP, LEVEL_NAMES, LEVELS, SETUP_FILE, load_variants  # noqa: E402

RES = os.path.join(EXP, 'results')
SRC = os.path.join(RES, 'detection')


def load(name):
    return json.load(open(os.path.join(SRC, f'{name}.json'), encoding='utf-8'))


def in_variant(test_id, level, variant, lists):
    if test_id.startswith(SETUP_FILE):   # the login runs before every UI and E2E test
        return bool({'ui', 'e2e'} & set(variant['levels']))
    if level not in variant['levels']:
        return False
    chosen = lists.get(level)
    return chosen is None or test_id in chosen


def variant_lists(variant):
    """Variants with a test list (e.g. W6) restrict a level to the tests of the file; the others take the whole level."""
    path = variant.get('test_list')
    if not path:
        return {}
    full = os.path.join(EXP, path)
    if not os.path.exists(full):
        return None
    data = json.load(open(full, encoding='utf-8'))
    # "*" means the whole level
    return {lvl: (None if data['tests'].get(lvl) == '*' else set(data['tests'].get(lvl, []))) for lvl in LEVELS}


def requirement_map():
    """Requirements checked by a test (from tests-requirements.csv); the key is like the test identifier."""
    path = os.path.join(EXP, 'tests-requirements.csv')
    out = {}
    if not os.path.exists(path):
        return out
    for row in csv.DictReader(open(path, encoding='utf-8')):
        if row['level'] in ('ui', 'e2e'):
            key = f"{row['file']} › {row['name']}"
        else:   # the test class is named like the file
            key = (os.path.splitext(os.path.basename(row['file']))[0], row['name'])
        out.setdefault(key, set()).update(row['reqs'].split())
    return out


def reqs_of(test_id, req_map):
    if test_id in req_map:
        return req_map[test_id]
    if '›' not in test_id:
        cls, method = test_id.rsplit('.', 1)
        return req_map.get((cls.rsplit('.', 1)[-1], method), set())
    return set()


def main():
    catalog = json.load(open(os.path.join(EXP, 'defects.json'), encoding='utf-8'))
    defects, categories = catalog['defects'], catalog['categories']
    if not os.path.exists(os.path.join(SRC, 'baseline.json')):
        sys.exit('No baseline results (detection.py baseline).')
    base_runs = load('baseline')['runs']
    all_tests = sorted(set().union(*(r['tests'] for r in base_runs)))
    level = {t: next(r['tests'][t]['level'] for r in base_runs if t in r['tests']) for t in all_tests}
    stable = [t for t in all_tests if all(r['tests'].get(t, {}).get('status') == 'passed' for r in base_runs)]
    unstable = [t for t in all_tests if t not in stable]
    times = {t: statistics.median(r['tests'][t]['seconds'] for r in base_runs if t in r['tests']) for t in stable}

    measured = [d for d in defects if os.path.exists(os.path.join(SRC, f'{d["id"]}.json'))]
    detect, problems = {}, {}
    for d in measured:
        runs = load(d['id'])['runs']
        detect[d['id']] = [t for t in stable
                           if all(r['tests'].get(t, {}).get('status') == 'failed' for r in runs)]
        bad = {k: v for r in runs for k, v in r['status'].items() if not v.startswith(('ok', 'inherited'))}
        if bad:
            problems[d['id']] = bad

    os.makedirs(RES, exist_ok=True)
    with open(os.path.join(RES, 'detection-matrix.csv'), 'w', newline='', encoding='utf-8') as f:
        w = csv.writer(f)
        w.writerow(['test', 'level', 'seconds'] + [d['id'] for d in measured])
        for t in stable:
            w.writerow([t, level[t], f'{times[t]:.3f}'] + [int(t in detect[d['id']]) for d in measured])
    json.dump({t: {'level': level[t], 'seconds': times[t]} for t in stable},
              open(os.path.join(RES, 'test-times.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    per_defect = {}
    for d in measured:
        lv = sorted({level[t] for t in detect[d['id']]}, key=LEVELS.index)
        per_defect[d['id']] = {'category': d['category'], 'severity': d['severity'], 'levels': lv,
                               'lowest_level': lv[0] if lv else None, 'tests': detect[d['id']]}
    json.dump(per_defect, open(os.path.join(RES, 'detection.json'), 'w', encoding='utf-8'),
              ensure_ascii=False, indent=1)

    # ── summary ──────────────────────────────────────────────────────
    L = ['# Defect detection - summary', '',
         f'Defects measured: {len(measured)}/{len(defects)}; baseline runs: {len(base_runs)}; '
         f'stable tests: {len(stable)}; unstable (excluded): {len(unstable)}.', '']
    found = [d for d in measured if detect[d['id']]]
    L.append(f'Defects detected by the full test suite: {len(found)}/{len(measured)}.')
    L += ['', '## Number of tests and defects detected at every level', '',
          '| Level | Tests | Defects detected | Defects detected only at this level |', '|---|---|---|---|']
    for lvl in LEVELS:
        n_tests = sum(1 for t in stable if level[t] == lvl)
        n_det = sum(1 for d in measured if lvl in per_defect[d['id']]['levels'])
        only = sum(1 for d in measured if per_defect[d['id']]['levels'] == [lvl])
        L.append(f'| {LEVEL_NAMES[lvl]} | {n_tests} | {n_det} | {only} |')

    L += ['', '## Lowest detection level per defect category', '',
          '| Category | ' + ' | '.join(LEVEL_NAMES[l] for l in LEVELS) + ' | undetected |',
          '|---' * (len(LEVELS) + 2) + '|']
    for cat, name in categories.items():
        c = Counter(per_defect[d['id']]['lowest_level'] for d in measured if d['category'] == cat)
        L.append(f'| {name} | ' + ' | '.join(str(c[l]) for l in LEVELS) + f' | {c[None]} |')

    L += ['', '## Effectiveness of the variants (from the matrix, without rerunning)', '',
          '| Variant | Levels | Tests | Detected defects | E(S) | Covered requirements | Sum of test times [s] |',
          '|---|---|---|---|---|---|---|']
    req_map = requirement_map()
    all_reqs = set().union(*req_map.values()) if req_map else set()
    no_reqs = [t for t in stable if not reqs_of(t, req_map) and not t.startswith(SETUP_FILE)]
    for name, v in load_variants().items():
        lists = variant_lists(v)
        if lists is None:
            L.append(f'| {name} | {", ".join(v["levels"])} | the test list does not exist yet | | | |')
            continue
        chosen = [t for t in stable if in_variant(t, level[t], v, lists)]
        hit = sum(1 for d in measured if set(detect[d['id']]) & set(chosen))
        e = hit / len(measured) if measured else 0
        covered = set().union(*(reqs_of(t, req_map) for t in chosen)) if chosen else set()
        missing = sorted(all_reqs - covered)
        cov = f'{len(covered)}/{len(all_reqs)}' + (f' (missing: {", ".join(missing)})' if missing else '')
        L.append(f'| {name} | {", ".join(LEVEL_NAMES[l] for l in v["levels"])} | {len(chosen)} | '
                 f'{hit}/{len(measured)} | {e:.1%} | {cov} | {sum(times[t] for t in chosen):.1f} |')
    if no_reqs:
        L += ['', f'Tests without assigned requirements (check tests-requirements.csv): {len(no_reqs)}.']
    L += ['', 'The sum of test times is not the regression time: it excludes the build, starting the environment '
          'and the parallelism of the pipeline jobs. The regression time is measured by the experiment-timing.yml workflow.']

    only_top = [d for d in measured if per_defect[d['id']]['levels']
                and set(per_defect[d['id']]['levels']) <= {'ui', 'e2e'}]
    L += ['', f'## Defects detected only by UI or E2E tests ({len(only_top)})', '']
    L += [f'- {d["id"]}: {d["description"]} ({", ".join(per_defect[d["id"]]["levels"])})' for d in only_top] or ['- none']
    missed = [d for d in measured if not detect[d['id']]]
    L += ['', f'## Defects detected by no test ({len(missed)})', '']
    L += [f'- {d["id"]}: {d["description"]}' for d in missed] or ['- none']
    if unstable:
        L += ['', '## Unstable tests in the baseline runs', ''] + [f'- `{t}`' for t in unstable]
    if problems:
        L += ['', '## Runs with problems (check the logs)', '']
        L += [f'- {k}: {v}' for k, v in problems.items()]
    open(os.path.join(RES, 'detection-summary.md'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    print('\n'.join(L[:4]))
    print(f'Results written to {RES}')


if __name__ == '__main__':
    main()
