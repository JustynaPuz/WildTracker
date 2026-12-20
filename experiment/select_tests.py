"""Selection of regression tests from the detection matrix (variant W6).

  pip install scipy numpy                          # integer programming solver (HiGHS)
  python3 experiment/select_tests.py               # cross-validation, Pareto front, the W6 list
  python3 experiment/select_tests.py --delta 0.05 --folds 5

Input data (from detection_matrix.py and timing.py):
  results/detection-matrix.csv   test, level, time, detection of every defect
  tests-requirements.csv         requirements checked by the tests
  results/timing/W0-*.json       pipeline job times for variant W0 (to determine the overheads)
  results/overheads.json         (optional) manually given overheads, override the determined ones

Time model: tests belong to groups executed in separate pipeline jobs: U (unit, together with the backend
build), I (integration), A (API) and B (UI and E2E, needs the frontend build F).
The time of group C_X = o_X + the sum of the times of the selected tests if the group has at least one test, otherwise 0.
Jobs I, A and B start after U, and B additionally after F, so the predicted regression time is
  T = max(C_U + C_I,  C_U + C_A,  max(C_U, C_F) + C_B).

Constraints (for the training defects): the number of defects detected by the selected tests is not smaller than
the number detected by all tests minus delta * the number of defects, and every requirement covered by the
full test suite is covered by at least one selected test.

Methods:
  ilp        integer programming: the solution optimal with respect to the model (reference point),
  greedy     the classic greedy method: the test with the largest gain (defects + requirements) per second,
             ignoring the job overheads and parallelism,
  heuristic  own two-stage method: (1) review of all combinations of groups U, I, A, B, (2) in every combination
             a greedy selection preferring lower levels and removal of redundant tests;
             the combination with the shortest predicted time is chosen.
"""
import argparse
import csv
import itertools
import json
import os
import random
import statistics
import sys
import glob

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import EXP, LEVELS, SETUP_FILE  # noqa: E402

RES = os.path.join(EXP, 'results')
GROUP = {'unit': 'U', 'integration': 'I', 'api': 'A', 'ui': 'B', 'e2e': 'B'}
JOB = {'U': 'Unit tests', 'I': 'Integration tests', 'A': 'API tests', 'B': 'UI and E2E tests', 'F': 'Frontend build'}


# ── data ────────────────────────────────────────────────────────────────────
def load_matrix():
    rows = list(csv.reader(open(os.path.join(RES, 'detection-matrix.csv'), encoding='utf-8')))
    defects = rows[0][3:]
    tests, detects = {}, {}
    for r in rows[1:]:
        tests[r[0]] = {'level': r[1], 'time': float(r[2])}
        detects[r[0]] = {d for d, v in zip(defects, r[3:]) if v == '1'}
    return tests, detects, defects


def load_requirements(tests):
    sys.path.insert(0, EXP)
    from detection_matrix import requirement_map, reqs_of
    req_map = requirement_map()
    return {t: reqs_of(t, req_map) for t in tests}


def load_overheads(tests):
    manual = os.path.join(RES, 'overheads.json')
    if os.path.exists(manual):
        return json.load(open(manual, encoding='utf-8'))
    runs = [json.load(open(f, encoding='utf-8')) for f in glob.glob(os.path.join(RES, 'timing', 'W0-*.json'))
            if not f.endswith('W0-0.json')]
    runs = [r for r in runs if r.get('all_passed')]
    if not runs:
        sys.exit('No W0 timing measurements (timing.py) and no results/overheads.json file.')
    job_times = {g: statistics.median([j['seconds'] for r in runs for j in r['jobs'] if j['name'] == name] or [0])
                 for g, name in JOB.items()}
    sums = {g: sum(t['time'] for k, t in tests.items() if GROUP[t['level']] == g) for g in 'UIAB'}
    over = {g: max(job_times[g] - sums[g], 0.0) for g in 'UIAB'}
    over['F'] = job_times['F']
    return over


# ── time model and constraints ──────────────────────────────────────────────────
class Problem:
    def __init__(self, tests, detects, reqs, over, train, delta):
        self.tests, self.detects, self.reqs, self.over = tests, detects, reqs, over
        self.setup = [t for t in tests if t.startswith(SETUP_FILE)]
        self.candidates = [t for t in tests if t not in self.setup]
        self.train = set(train)
        self.found_all = {d for t in tests for d in detects[t]} & self.train
        self.need = len(self.found_all) - delta * len(self.train)
        self.all_reqs = set().union(*reqs.values())

    def groups(self, sel):
        return {GROUP[self.tests[t]['level']] for t in sel}

    def full(self, sel):
        """The selected tests together with the login, which always runs before the UI and E2E tests."""
        return set(sel) | (set(self.setup) if 'B' in self.groups(sel) else set())

    def time(self, sel):
        sel = self.full(sel)
        c = {g: 0.0 for g in 'UIAB'}
        for g in self.groups(sel):
            c[g] = self.over[g]
        for t in sel:
            c[GROUP[self.tests[t]['level']]] += self.tests[t]['time']
        f = self.over['F'] if c['B'] else 0.0
        return max(c['U'] + c['I'], c['U'] + c['A'], max(c['U'], f) + c['B'])

    def found(self, sel, defects=None):
        defects = self.train if defects is None else defects
        return {d for t in self.full(sel) for d in self.detects[t]} & set(defects)

    def covered(self, sel):
        return set().union(*(self.reqs[t] for t in self.full(sel))) if sel else set()

    def feasible(self, sel):
        return len(self.found(sel)) >= self.need - 1e-9 and self.covered(sel) >= self.all_reqs


# ── methods ─────────────────────────────────────────────────────────────────
def greedy(p, pool, prefer_low=False):
    sel, found, cov = set(), set(), set()
    while not p.feasible(sel):
        best, best_key = None, None
        for t in pool:
            if t in sel:
                continue
            gain = len((p.detects[t] & p.train) - found) + len(p.reqs[t] - cov)
            if gain == 0:
                continue
            key = (gain / max(p.tests[t]['time'], 0.01),
                   -LEVELS.index(p.tests[t]['level']) if prefer_low else 0)
            if best_key is None or key > best_key:
                best, best_key = t, key
        if best is None:
            return None   # the constraints cannot be met with this pool of tests
        sel.add(best)
        found |= p.detects[best] & p.train
        cov |= p.reqs[best]
    return sel


def remove_redundant(p, sel):
    for t in sorted(sel, key=lambda x: -p.tests[x]['time']):
        if p.feasible(sel - {t}):
            sel = sel - {t}
    return sel


def heuristic(p):
    best, best_time = None, None
    for k in range(1, 5):
        for combo in itertools.combinations('UIAB', k):
            pool = [t for t in p.candidates if GROUP[p.tests[t]['level']] in combo]
            sel = greedy(p, pool, prefer_low=True)
            if sel is None:
                continue
            sel = remove_redundant(p, sel)
            t = p.time(sel)
            if best_time is None or t < best_time:
                best, best_time = sel, t
    return best


def ilp(p, time_limit=120):
    """Integer model solved with the HiGHS solver (scipy.optimize.milp)."""
    import numpy as np
    from scipy.optimize import Bounds, LinearConstraint, milp
    cand, found = p.candidates, sorted(p.found_all)
    groups = 'UIAB'
    n_x, n_y, n_z = len(cand), len(groups), len(found)
    ix = {t: i for i, t in enumerate(cand)}
    iy = {g: n_x + i for i, g in enumerate(groups)}
    iz = {d: n_x + n_y + i for i, d in enumerate(found)}
    iT = n_x + n_y + n_z
    n = iT + 1
    setup_time = sum(p.tests[s]['time'] for s in p.setup)
    rows, lo, hi = [], [], []

    def add(coefs, low, high=np.inf):
        row = np.zeros(n)
        for k, v in coefs:
            row[k] += v
        rows.append(row)
        lo.append(low)
        hi.append(high)

    def cost(g):   # coefficients of C_g = o_g y_g + sum t_j x_j (+ the login in group B)
        c = [(iy[g], p.over[g] + (setup_time if g == 'B' else 0))]
        return c + [(ix[t], p.tests[t]['time']) for t in cand if GROUP[p.tests[t]['level']] == g]

    neg = lambda cs: [(k, -v) for k, v in cs]
    add([(iT, 1)] + neg(cost('U')) + neg(cost('I')), 0)
    add([(iT, 1)] + neg(cost('U')) + neg(cost('A')), 0)
    add([(iT, 1)] + neg(cost('U')) + neg(cost('B')), 0)
    add([(iT, 1), (iy['B'], -p.over['F'])] + neg(cost('B')), 0)
    for t in cand:                                   # a test only in a group that runs
        add([(iy[GROUP[p.tests[t]['level']]], 1), (ix[t], -1)], 0)
    for g in groups:                                 # a group without tests does not run
        add([(iy[g], -1)] + [(ix[t], 1) for t in cand if GROUP[p.tests[t]['level']] == g], 0)
    for d in found:                                  # a defect is detected only by a selected test
        cs = [(ix[t], 1) for t in cand if d in p.detects[t]]
        if any(d in p.detects[s] for s in p.setup):
            cs.append((iy['B'], 1))
        add(cs + [(iz[d], -1)], 0)
    add([(iz[d], 1) for d in found], p.need)
    for r in p.all_reqs:                             # every requirement covered
        cs = [(ix[t], 1) for t in cand if r in p.reqs[t]]
        if any(r in p.reqs[s] for s in p.setup):
            cs.append((iy['B'], 1))
        add(cs, 1)
    c = np.zeros(n)
    c[iT] = 1
    for t in cand:
        c[ix[t]] = 1e-4 * p.tests[t]['time']        # with an equal time, fewer tests
    integrality = np.ones(n)
    integrality[iT] = 0
    upper = np.ones(n)
    upper[iT] = np.inf
    res = milp(c, constraints=LinearConstraint(np.array(rows), lo, hi), integrality=integrality,
               bounds=Bounds(np.zeros(n), upper), options={'time_limit': time_limit})
    if res.x is None:
        return None
    return {t for t in cand if res.x[ix[t]] > 0.5}


METHODS = {'ilp': ilp, 'greedy': lambda p: greedy(p, p.candidates), 'heuristic': heuristic}


# ── experiment ────────────────────────────────────────────────────────────
def folds(defects, k, seed):
    """Stratified split: the defects of every category are spread evenly across the folds."""
    by_cat = {}
    for d in defects:
        by_cat.setdefault(d.split('-')[1].rstrip('0123456789'), []).append(d)
    rng = random.Random(seed)
    out = [[] for _ in range(k)]
    for ds in by_cat.values():
        ds = ds[:]
        rng.shuffle(ds)
        for i, d in enumerate(ds):
            out[i % k].append(d)
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--delta', type=float, default=0.05)
    ap.add_argument('--folds', type=int, default=5)
    ap.add_argument('--seed', type=int, default=2026)
    ap.add_argument('--w6-method', default='heuristic', choices=list(METHODS))
    args = ap.parse_args()

    tests, detects, defects = load_matrix()
    reqs = load_requirements(tests)
    over = load_overheads(tests)
    L = ['# Test selection from the detection matrix', '',
         f'Tests: {len(tests)}, defects: {len(defects)}, delta: {args.delta:.0%}, folds: {args.folds}.',
         'Job overheads [s]: ' + ', '.join(f'{g} {v:.0f}' for g, v in over.items()), '']

    full = Problem(tests, detects, reqs, over, defects, args.delta)
    L += [f'All tests: predicted time {full.time(full.candidates):.0f} s, '
          f'detected defects {len(full.found(full.candidates))}/{len(defects)}.', '',
          '## Cross-validation (selection on the training defects, evaluation on the others)', '',
          '| Method | Predicted time [s] (mean) | Tests (mean) | E on the test defects | '
          'E of all tests on these defects | Constraint met in folds |', '|---|---|---|---|---|---|']
    parts = folds(defects, args.folds, args.seed)
    summary = {'delta': args.delta, 'overheads': over, 'validation': {}, 'pareto': [],
               'all_tests': {'seconds': full.time(full.candidates), 'detected': len(full.found(full.candidates)),
                             'defects': len(defects)}}
    for name, method in METHODS.items():
        times, sizes, e_sel, e_all, ok = [], [], [], [], 0
        for i in range(args.folds):
            test_set = set(parts[i])
            p = Problem(tests, detects, reqs, over, [d for d in defects if d not in test_set], args.delta)
            sel = method(p)
            if sel is None:
                continue
            times.append(p.time(sel))
            sizes.append(len(p.full(sel)))
            a = len(p.found(sel, test_set)) / len(test_set)
            b = len(p.found(p.candidates, test_set)) / len(test_set)
            e_sel.append(a)
            e_all.append(b)
            ok += a >= b - args.delta - 1e-9
        if times:
            summary['validation'][name] = {'seconds': statistics.mean(times), 'tests': statistics.mean(sizes),
                                           'E_selected': statistics.mean(e_sel), 'E_all': statistics.mean(e_all),
                                           'folds_ok': ok, 'folds': args.folds}
            L.append(f'| {name} | {statistics.mean(times):.0f} | {statistics.mean(sizes):.0f} | '
                     f'{statistics.mean(e_sel):.1%} | {statistics.mean(e_all):.1%} | {ok}/{args.folds} |')
        else:
            L.append(f'| {name} | no solution | | | | |')

    L += ['', '## Pareto front (ILP on all defects, predicted time)', '',
          '| delta | Predicted time [s] | Tests | Detected defects |', '|---|---|---|---|']
    for d in (0.0, 0.025, 0.05, 0.10, 0.15, 0.20):
        p = Problem(tests, detects, reqs, over, defects, d)
        sel = ilp(p)
        if sel is not None:
            summary['pareto'].append({'delta': d, 'seconds': p.time(sel), 'tests': len(p.full(sel)),
                                      'detected': len(p.found(sel))})
            L.append(f'| {d:.1%} | {p.time(sel):.0f} | {len(p.full(sel))} | {len(p.found(sel))}/{len(defects)} |')

    sel = METHODS[args.w6_method](full)
    if sel is None:
        sys.exit('Variant W6 could not be determined.')
    chosen = full.full(sel)
    out = {'method': args.w6_method, 'delta': args.delta, 'predicted_seconds': round(full.time(sel), 1),
           'tests': {lvl: sorted(t for t in chosen if tests[t]['level'] == lvl) for lvl in LEVELS}}
    summary['W6'] = {'method': args.w6_method, 'seconds': full.time(sel), 'detected': len(full.found(sel)),
                     'tests': {lvl: len(v) for lvl, v in out['tests'].items()}}
    json.dump(summary, open(os.path.join(RES, 'selection.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    json.dump(out, open(os.path.join(RES, 'W6-tests.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    L += ['', f'## Variant W6 ({args.w6_method}, all defects)', '',
          f'Predicted time: {full.time(sel):.0f} s; detected defects: {len(full.found(sel))}/{len(defects)}; '
          'tests: ' + ', '.join(f'{lvl} {len(v)}' for lvl, v in out['tests'].items()) + '.',
          'Test list: results/W6-tests.json (measure the time with the experiment-timing.yml workflow, variant W6).']
    open(os.path.join(RES, 'selection.md'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    print('\n'.join(L))


if __name__ == '__main__':
    main()
