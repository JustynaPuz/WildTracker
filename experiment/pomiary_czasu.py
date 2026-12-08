"""Powtarzane pomiary czasu regresji wariantów w GitHub Actions i ich analiza.

Wymaga zalogowanego GitHub CLI (gh auth login) i workflow eksperyment-czas.yml w gałęzi domyślnej.

  python3 experiment/pomiary_czasu.py uruchom --powtorzenia 25                 # wszystkie warianty
  python3 experiment/pomiary_czasu.py uruchom --warianty W0,W2 --powtorzenia 25 --ref eksperyment
  python3 experiment/pomiary_czasu.py analiza

Przed serią każdy wariant jest uruchamiany raz jako rozgrzewka (powtórzenie 0, np. wypełnienie pamięci
podręcznej pakietów NuGet i npm); rozgrzewka nie wchodzi do analizy.
Analiza: mediana z 95% przedziałem ufności (bootstrap), porównanie każdego wariantu z W0 testem
Manna-Whitneya (przybliżenie normalne, poprawka Holma) i miarą efektu A12 Varghi-Delaneya.

Uruchomienia idą jedno po drugim (następne startuje po zakończeniu poprzedniego), a w każdej rundzie
warianty mają losową kolejność, żeby zmiany obciążenia runnerów w czasie nie faworyzowały żadnego wariantu.
Każdy wynik trafia do experiment/wyniki/czas/<wariant>-<powtórzenie>.json; przerwaną serię można wznowić.
Do analizy brane są tylko uruchomienia, w których wszystkie zadania zakończyły się powodzeniem.
"""
import argparse
import glob
import json
import math
import os
import random
import statistics
import subprocess
import sys
import tempfile
import time
from collections import Counter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from wspolne import EXP, load_variants  # noqa: E402

OUT = os.path.join(EXP, 'wyniki', 'czas')
WORKFLOW = 'eksperyment-czas.yml'


def gh(*args):
    return subprocess.run(['gh', *args], check=True, capture_output=True, text=True).stdout


def dispatch_and_wait(variant, rep, ref):
    before = {r['databaseId'] for r in json.loads(gh('run', 'list', '--workflow', WORKFLOW, '--limit', '20',
                                                      '--json', 'databaseId'))}
    args = ['workflow', 'run', WORKFLOW, '-f', f'wariant={variant}', '-f', f'powtorzenie={rep}']
    if ref:
        args += ['--ref', ref]
    gh(*args)
    run_id = None
    for _ in range(60):   # nowe uruchomienie pojawia się na liście po kilku sekundach
        time.sleep(5)
        runs = json.loads(gh('run', 'list', '--workflow', WORKFLOW, '--limit', '20', '--json', 'databaseId'))
        new = [r['databaseId'] for r in runs if r['databaseId'] not in before]
        if new:
            run_id = max(new)
            break
    if run_id is None:
        raise RuntimeError('Nie znaleziono uruchomienia workflow')
    subprocess.run(['gh', 'run', 'watch', str(run_id), '--interval', '30'], stdout=subprocess.DEVNULL)
    with tempfile.TemporaryDirectory() as tmp:
        gh('run', 'download', str(run_id), '--pattern', 'czas-*', '--dir', tmp)
        path = glob.glob(os.path.join(tmp, '**', 'timing.json'), recursive=True)[0]
        data = json.load(open(path, encoding='utf-8'))
    json.dump(data, open(os.path.join(OUT, f'{variant}-{rep}.json'), 'w', encoding='utf-8'), indent=1)
    return data


def run(args):
    os.makedirs(OUT, exist_ok=True)
    variants = args.warianty.split(',') if args.warianty else list(load_variants())
    rng = random.Random(args.ziarno)
    for rep in range(0, args.powtorzenia + 1):   # 0 = rozgrzewka
        order = variants[:]
        rng.shuffle(order)
        for v in order:
            if os.path.exists(os.path.join(OUT, f'{v}-{rep}.json')):
                continue
            data = dispatch_and_wait(v, rep, args.ref)
            ok = 'OK' if data['all_passed'] else 'NIEPOWODZENIE'
            print(f'{v} #{rep}: {data["wall_clock_seconds"]} s ({ok}, run {data["run_id"]})', flush=True)


def bootstrap_ci(values, stat=statistics.median, n=5000, seed=1):
    rng = random.Random(seed)
    sims = sorted(stat([rng.choice(values) for _ in values]) for _ in range(n))
    return sims[int(0.025 * n)], sims[int(0.975 * n) - 1]


def mann_whitney(a, b):
    """Dwustronny test Manna-Whitneya (przybliżenie normalne z poprawką na rangi wiązane) i A12."""
    pooled = sorted((v, i) for i, v in enumerate(a + b))
    ranks = [0.0] * len(pooled)
    i = 0
    while i < len(pooled):
        j = i
        while j + 1 < len(pooled) and pooled[j + 1][0] == pooled[i][0]:
            j += 1
        for k in range(i, j + 1):
            ranks[pooled[k][1]] = (i + j) / 2 + 1
        i = j + 1
    n1, n2 = len(a), len(b)
    u1 = sum(ranks[:n1]) - n1 * (n1 + 1) / 2
    ties = Counter(a + b)
    n = n1 + n2
    var = n1 * n2 / 12 * ((n + 1) - sum(t ** 3 - t for t in ties.values()) / (n * (n - 1)))
    z = (u1 - n1 * n2 / 2) / math.sqrt(var) if var > 0 else 0.0
    p = math.erfc(abs(z) / math.sqrt(2))
    a12 = u1 / (n1 * n2)   # prawdopodobieństwo, że losowy czas z a jest większy niż z b
    return p, a12


def holm(pvalues):
    order = sorted(pvalues, key=pvalues.get)
    adjusted, running = {}, 0.0
    for i, k in enumerate(order):
        running = max(running, min(1.0, (len(order) - i) * pvalues[k]))
        adjusted[k] = running
    return adjusted


def analyse():
    rows, L = [], ['# Czas wykonania testów regresyjnych — podsumowanie', '',
                   '| Wariant | n | Mediana [s] | 95% CI mediany [s] | Q1–Q3 [s] | Średnia [s] | Odch. std. [s] |',
                   '|---|---|---|---|---|---|---|']
    per_job = {}
    for v in load_variants():
        data = [json.load(open(f, encoding='utf-8')) for f in sorted(glob.glob(os.path.join(OUT, f'{v}-*.json')))
                if not f.endswith(f'{v}-0.json')]   # bez rozgrzewki
        ok = [d for d in data if d['all_passed']]
        if not ok:
            L.append(f'| {v} | 0 | | | | | |')
            continue
        t = [d['wall_clock_seconds'] for d in ok]
        q = statistics.quantiles(t, n=4) if len(t) > 1 else [t[0]] * 3
        lo, hi = bootstrap_ci(t)
        sd = statistics.stdev(t) if len(t) > 1 else 0
        L.append(f'| {v} | {len(t)} | {statistics.median(t):.0f} | {lo:.0f}–{hi:.0f} | {q[0]:.0f}–{q[2]:.0f} | '
                 f'{statistics.mean(t):.0f} | {sd:.0f} |')
        if len(data) > len(ok):
            L.append(f'|  | pominięte uruchomienia z niepowodzeniem: {len(data) - len(ok)} | | | | | |')
        rows += [(v, d['powtorzenie'], d['run_id'], d['wall_clock_seconds']) for d in ok]
        jobs = {}
        for d in ok:
            for j in d['jobs']:
                jobs.setdefault(j['name'], []).append(j['seconds'])
        per_job[v] = {k: statistics.median(x) for k, x in jobs.items()}
    times = {v: [r[3] for r in rows if r[0] == v] for v in load_variants()}
    if len(times.get('W0', [])) > 1:
        tests = {v: mann_whitney(t, times['W0']) for v, t in times.items() if v != 'W0' and len(t) > 1}
        adj = holm({v: x[0] for v, x in tests.items()})
        L += ['', '## Porównanie z wariantem W0', '',
              '| Wariant | Różnica median [s] | Zmiana [%] | p (Holm) | A12 |', '|---|---|---|---|---|']
        m0 = statistics.median(times['W0'])
        for v, (p, a12) in tests.items():
            m = statistics.median(times[v])
            L.append(f'| {v} | {m - m0:+.0f} | {(m - m0) / m0:+.1%} | {adj[v]:.4f} | {a12:.2f} |')
        L += ['', 'A12 < 0,5 oznacza, że wariant wykonuje się zwykle krócej niż W0 (0,5: brak różnicy).']
    L += ['', '## Mediana czasu zadań pipeline’u [s]', '']
    names = sorted({k for x in per_job.values() for k in x})
    L += ['| Wariant | ' + ' | '.join(names) + ' |', '|---' * (len(names) + 1) + '|']
    for v, x in per_job.items():
        L.append(f'| {v} | ' + ' | '.join(f'{x[k]:.0f}' if k in x else '–' for k in names) + ' |')
    os.makedirs(os.path.join(EXP, 'wyniki'), exist_ok=True)
    with open(os.path.join(EXP, 'wyniki', 'czas.csv'), 'w', encoding='utf-8') as f:
        f.write('wariant,powtorzenie,run_id,czas_s\n')
        f.writelines(f'{a},{b},{c},{d}\n' for a, b, c, d in rows)
    open(os.path.join(EXP, 'wyniki', 'czas-podsumowanie.md'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    print('\n'.join(L))


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('tryb', choices=['uruchom', 'analiza'])
    p.add_argument('--warianty', help='np. W0,W2 (domyślnie wszystkie z warianty.json)')
    p.add_argument('--powtorzenia', type=int, default=25)
    p.add_argument('--ref', help='gałąź z kodem do zmierzenia (domyślnie gałąź domyślna)')
    p.add_argument('--ziarno', type=int, default=2026, help='ziarno losowej kolejności wariantów')
    args = p.parse_args()
    run(args) if args.tryb == 'uruchom' else analyse()


if __name__ == '__main__':
    main()
