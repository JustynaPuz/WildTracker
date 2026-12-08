"""Dobór testów regresyjnych na podstawie macierzy wykrywalności (wariant W6).

  pip install scipy numpy                          # solver programowania całkowitoliczbowego (HiGHS)
  python3 experiment/dobor_testow.py               # walidacja krzyżowa, front Pareto, lista W6
  python3 experiment/dobor_testow.py --delta 0.05 --foldy 5

Dane wejściowe (z macierz_wykrywalnosci.py i pomiary_czasu.py):
  wyniki/macierz-wykrywalnosci.csv   test, poziom, czas, wykrycie każdego defektu
  testy-wymagania.csv                wymagania sprawdzane przez testy
  wyniki/czas/W0-*.json              czasy zadań pipeline'u dla wariantu W0 (do wyznaczenia narzutów)
  wyniki/narzuty.json                (opcjonalnie) narzuty podane ręcznie, nadpisują wyznaczone

Model czasu: testy należą do grup wykonywanych w osobnych zadaniach pipeline'u: U (jednostkowe, razem
z budowaniem backendu), I (integracyjne), A (API) oraz B (UI i E2E, wymaga budowania frontendu F).
Czas grupy C_X = o_X + suma czasów wybranych testów, jeśli grupa ma choć jeden test, inaczej 0.
Zadania I, A i B zaczynają się po U, a B dodatkowo po F, więc przewidywany czas regresji to
  T = max(C_U + C_I,  C_U + C_A,  max(C_U, C_F) + C_B).

Warunki (dla defektów uczących): liczba defektów wykrytych przez wybrane testy nie mniejsza niż liczba
wykrytych przez wszystkie testy minus delta * liczba defektów, oraz każde wymaganie pokryte przez
pełny zbiór testów pokryte przez co najmniej jeden wybrany test.

Metody:
  ilp        programowanie całkowitoliczbowe: rozwiązanie optymalne względem modelu (punkt odniesienia),
  zachlanna  klasyczna metoda zachłanna: test o największym przyroście (defekty + wymagania) na sekundę,
             bez uwzględnienia narzutów i równoległości zadań,
  heurystyka metoda własna, dwuetapowa: (1) przegląd wszystkich kombinacji grup U, I, A, B, (2) w każdej
             kombinacji dobór zachłanny z preferencją niższych poziomów i usunięcie testów nadmiarowych;
             wybierana jest kombinacja o najkrótszym przewidywanym czasie.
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
from wspolne import EXP, LEVELS, SETUP_FILE  # noqa: E402

RES = os.path.join(EXP, 'wyniki')
GROUP = {'unit': 'U', 'integration': 'I', 'api': 'A', 'ui': 'B', 'e2e': 'B'}
JOB = {'U': 'Unit tests', 'I': 'Integration tests', 'A': 'API tests', 'B': 'UI and E2E tests', 'F': 'Frontend build'}


# ── dane ────────────────────────────────────────────────────────────────────
def load_matrix():
    rows = list(csv.reader(open(os.path.join(RES, 'macierz-wykrywalnosci.csv'), encoding='utf-8')))
    defects = rows[0][3:]
    tests, detects = {}, {}
    for r in rows[1:]:
        tests[r[0]] = {'level': r[1], 'time': float(r[2])}
        detects[r[0]] = {d for d, v in zip(defects, r[3:]) if v == '1'}
    return tests, detects, defects


def load_requirements(tests):
    sys.path.insert(0, EXP)
    from macierz_wykrywalnosci import requirement_map, reqs_of
    req_map = requirement_map()
    return {t: reqs_of(t, req_map) for t in tests}


def load_overheads(tests):
    manual = os.path.join(RES, 'narzuty.json')
    if os.path.exists(manual):
        return json.load(open(manual, encoding='utf-8'))
    runs = [json.load(open(f, encoding='utf-8')) for f in glob.glob(os.path.join(RES, 'czas', 'W0-*.json'))
            if not f.endswith('W0-0.json')]
    runs = [r for r in runs if r.get('all_passed')]
    if not runs:
        sys.exit('Brak pomiarów czasu W0 (pomiary_czasu.py) ani pliku wyniki/narzuty.json.')
    job_times = {g: statistics.median([j['seconds'] for r in runs for j in r['jobs'] if j['name'] == name] or [0])
                 for g, name in JOB.items()}
    sums = {g: sum(t['time'] for k, t in tests.items() if GROUP[t['level']] == g) for g in 'UIAB'}
    over = {g: max(job_times[g] - sums[g], 0.0) for g in 'UIAB'}
    over['F'] = job_times['F']
    return over


# ── model czasu i warunki ──────────────────────────────────────────────────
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
        """Wybrane testy wraz z logowaniem, które wykonuje się zawsze przed testami UI i E2E."""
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


# ── metody ─────────────────────────────────────────────────────────────────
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
            return None   # w tej puli testów warunków nie da się spełnić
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
    """Model całkowitoliczbowy rozwiązywany solverem HiGHS (scipy.optimize.milp)."""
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

    def cost(g):   # współczynniki C_g = o_g y_g + suma t_j x_j (+ logowanie w grupie B)
        c = [(iy[g], p.over[g] + (setup_time if g == 'B' else 0))]
        return c + [(ix[t], p.tests[t]['time']) for t in cand if GROUP[p.tests[t]['level']] == g]

    neg = lambda cs: [(k, -v) for k, v in cs]
    add([(iT, 1)] + neg(cost('U')) + neg(cost('I')), 0)
    add([(iT, 1)] + neg(cost('U')) + neg(cost('A')), 0)
    add([(iT, 1)] + neg(cost('U')) + neg(cost('B')), 0)
    add([(iT, 1), (iy['B'], -p.over['F'])] + neg(cost('B')), 0)
    for t in cand:                                   # test tylko w uruchomionej grupie
        add([(iy[GROUP[p.tests[t]['level']]], 1), (ix[t], -1)], 0)
    for g in groups:                                 # grupa bez testów nie jest uruchamiana
        add([(iy[g], -1)] + [(ix[t], 1) for t in cand if GROUP[p.tests[t]['level']] == g], 0)
    for d in found:                                  # defekt wykryty tylko przez wybrany test
        cs = [(ix[t], 1) for t in cand if d in p.detects[t]]
        if any(d in p.detects[s] for s in p.setup):
            cs.append((iy['B'], 1))
        add(cs + [(iz[d], -1)], 0)
    add([(iz[d], 1) for d in found], p.need)
    for r in p.all_reqs:                             # każde wymaganie pokryte
        cs = [(ix[t], 1) for t in cand if r in p.reqs[t]]
        if any(r in p.reqs[s] for s in p.setup):
            cs.append((iy['B'], 1))
        add(cs, 1)
    c = np.zeros(n)
    c[iT] = 1
    for t in cand:
        c[ix[t]] = 1e-4 * p.tests[t]['time']        # przy równym czasie mniej testów
    integrality = np.ones(n)
    integrality[iT] = 0
    upper = np.ones(n)
    upper[iT] = np.inf
    res = milp(c, constraints=LinearConstraint(np.array(rows), lo, hi), integrality=integrality,
               bounds=Bounds(np.zeros(n), upper), options={'time_limit': time_limit})
    if res.x is None:
        return None
    return {t for t in cand if res.x[ix[t]] > 0.5}


METHODS = {'ilp': ilp, 'zachlanna': lambda p: greedy(p, p.candidates), 'heurystyka': heuristic}


# ── eksperyment ────────────────────────────────────────────────────────────
def folds(defects, k, seed):
    """Podział warstwowy: defekty każdej kategorii rozłożone równo między foldy."""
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
    ap.add_argument('--foldy', type=int, default=5)
    ap.add_argument('--ziarno', type=int, default=2026)
    ap.add_argument('--metoda-w6', default='heurystyka', choices=list(METHODS))
    args = ap.parse_args()

    tests, detects, defects = load_matrix()
    reqs = load_requirements(tests)
    over = load_overheads(tests)
    L = ['# Dobór testów na podstawie macierzy wykrywalności', '',
         f'Testy: {len(tests)}, defekty: {len(defects)}, delta: {args.delta:.0%}, foldy: {args.foldy}.',
         'Narzuty zadań [s]: ' + ', '.join(f'{g} {v:.0f}' for g, v in over.items()), '']

    full = Problem(tests, detects, reqs, over, defects, args.delta)
    L += [f'Wszystkie testy: przewidywany czas {full.time(full.candidates):.0f} s, '
          f'wykryte defekty {len(full.found(full.candidates))}/{len(defects)}.', '',
          '## Walidacja krzyżowa (dobór na defektach uczących, ocena na pozostałych)', '',
          '| Metoda | Przewidywany czas [s] (średnia) | Testy (średnia) | E na defektach testowych | '
          'E wszystkich testów na tych defektach | Warunek spełniony w foldach |', '|---|---|---|---|---|---|']
    parts = folds(defects, args.foldy, args.ziarno)
    summary = {'delta': args.delta, 'narzuty': over, 'walidacja': {}, 'pareto': [],
               'wszystkie_testy': {'czas_s': full.time(full.candidates), 'wykryte': len(full.found(full.candidates)),
                                   'defekty': len(defects)}}
    for name, method in METHODS.items():
        times, sizes, e_sel, e_all, ok = [], [], [], [], 0
        for i in range(args.foldy):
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
            summary['walidacja'][name] = {'czas_s': statistics.mean(times), 'testy': statistics.mean(sizes),
                                          'E_wybrane': statistics.mean(e_sel), 'E_wszystkie': statistics.mean(e_all),
                                          'foldy_ok': ok, 'foldy': args.foldy}
            L.append(f'| {name} | {statistics.mean(times):.0f} | {statistics.mean(sizes):.0f} | '
                     f'{statistics.mean(e_sel):.1%} | {statistics.mean(e_all):.1%} | {ok}/{args.foldy} |')
        else:
            L.append(f'| {name} | brak rozwiązania | | | | |')

    L += ['', '## Front Pareto (ILP na wszystkich defektach, przewidywany czas)', '',
          '| delta | Przewidywany czas [s] | Testy | Wykryte defekty |', '|---|---|---|---|']
    for d in (0.0, 0.025, 0.05, 0.10, 0.15, 0.20):
        p = Problem(tests, detects, reqs, over, defects, d)
        sel = ilp(p)
        if sel is not None:
            summary['pareto'].append({'delta': d, 'czas_s': p.time(sel), 'testy': len(p.full(sel)),
                                      'wykryte': len(p.found(sel))})
            L.append(f'| {d:.1%} | {p.time(sel):.0f} | {len(p.full(sel))} | {len(p.found(sel))}/{len(defects)} |')

    sel = METHODS[args.metoda_w6](full)
    if sel is None:
        sys.exit('Nie udało się wyznaczyć wariantu W6.')
    chosen = full.full(sel)
    out = {'metoda': args.metoda_w6, 'delta': args.delta, 'przewidywany_czas_s': round(full.time(sel), 1),
           'testy': {lvl: sorted(t for t in chosen if tests[t]['level'] == lvl) for lvl in LEVELS}}
    summary['W6'] = {'metoda': args.metoda_w6, 'czas_s': full.time(sel), 'wykryte': len(full.found(sel)),
                     'testy': {lvl: len(v) for lvl, v in out['testy'].items()}}
    json.dump(summary, open(os.path.join(RES, 'dobor-testow.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    json.dump(out, open(os.path.join(RES, 'W6-testy.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    L += ['', f'## Wariant W6 ({args.metoda_w6}, wszystkie defekty)', '',
          f'Przewidywany czas: {full.time(sel):.0f} s; wykryte defekty: {len(full.found(sel))}/{len(defects)}; '
          'testy: ' + ', '.join(f'{lvl} {len(v)}' for lvl, v in out['testy'].items()) + '.',
          'Lista testów: wyniki/W6-testy.json (czas zmierzyć workflow eksperyment-czas.yml, wariant W6).']
    open(os.path.join(RES, 'dobor-testow.md'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    print('\n'.join(L))


if __name__ == '__main__':
    main()
