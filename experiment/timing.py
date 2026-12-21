"""Repeated measurements of the regression time of the variants in GitHub Actions, and their analysis.

Requires a logged-in GitHub CLI (gh auth login) and the experiment-timing.yml workflow on the default branch.

  python3 experiment/timing.py run --repetitions 25                 # all variants
  python3 experiment/timing.py run --variants W0,W2 --repetitions 25 --ref develop
  python3 experiment/timing.py analyze

Before the series every variant is run once as a warm-up (repetition 0, e.g. to fill the NuGet and npm
package caches); the warm-up is not part of the analysis.
Analysis: median with a 95% confidence interval (bootstrap), comparison of every variant with W0 using the
Mann-Whitney test (normal approximation, Holm correction) and the Vargha-Delaney A12 effect size.

The runs go one after another (the next starts when the previous one has finished) and in every round
the variants are in random order, so that changes of the runner load over time do not favour any variant.
Every result goes to experiment/results/timing/<variant>-<repetition>.json; an interrupted series can be resumed.
Only the runs in which all jobs succeeded are used in the analysis.
"""
import argparse
import glob
import json
import math
import os
import random
import statistics
import sys
import tempfile
import time
from collections import Counter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dispatch  # noqa: E402
from common import EXP, load_variants  # noqa: E402

OUT = os.path.join(EXP, 'results', 'timing')
WORKFLOW = 'experiment-timing.yml'


def dispatch_and_wait(variant, rep, ref, batch='', w6_run_id=''):
    title = f'Regression time {variant} (repetition {rep}) {batch}'.strip()
    fields = {'variant': variant, 'repetition': rep, 'batch': batch, 'w6_run_id': w6_run_id}
    run_id = dispatch.dispatch(WORKFLOW, fields, ref, title)
    dispatch.wait(run_id)
    with tempfile.TemporaryDirectory() as tmp:
        dispatch.gh('run', 'download', str(run_id), '--pattern', 'timing-*', '--dir', tmp)
        path = glob.glob(os.path.join(tmp, '**', 'timing.json'), recursive=True)[0]
        data = json.load(open(path, encoding='utf-8'))
    json.dump(data, open(os.path.join(OUT, f'{variant}-{rep}.json'), 'w', encoding='utf-8'), indent=1)
    return data


def run(args):
    os.makedirs(OUT, exist_ok=True)
    variants = args.variants.split(',') if args.variants else list(load_variants())
    rng = random.Random(args.seed)
    for rep in range(0, args.repetitions + 1):   # 0 = warm-up
        order = variants[:]
        rng.shuffle(order)
        for v in order:
            if os.path.exists(os.path.join(OUT, f'{v}-{rep}.json')):
                continue
            data = None
            for attempt in range(1, 4):   # a failed attempt (API error, no artifact) is repeated with a new run
                try:
                    data = dispatch_and_wait(v, rep, args.ref, args.batch, args.w6_run_id)
                    break
                except Exception as e:   # noqa: BLE001
                    print(f'{v} #{rep}: attempt {attempt}/3 failed: {e}', flush=True)
                    time.sleep(60)
            if data is None:
                sys.exit(f'{v} #{rep}: the measurement failed three times')
            ok = 'OK' if data['all_passed'] else 'FAILED'
            print(f'{v} #{rep}: {data["wall_clock_seconds"]} s ({ok}, run {data["run_id"]})', flush=True)


def bootstrap_ci(values, stat=statistics.median, n=5000, seed=1):
    rng = random.Random(seed)
    sims = sorted(stat([rng.choice(values) for _ in values]) for _ in range(n))
    return sims[int(0.025 * n)], sims[int(0.975 * n) - 1]


def mann_whitney(a, b):
    """Two-sided Mann-Whitney test (normal approximation with a tie correction) and A12."""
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
    a12 = u1 / (n1 * n2)   # probability that a random time from a is greater than one from b
    return p, a12


def holm(pvalues):
    order = sorted(pvalues, key=pvalues.get)
    adjusted, running = {}, 0.0
    for i, k in enumerate(order):
        running = max(running, min(1.0, (len(order) - i) * pvalues[k]))
        adjusted[k] = running
    return adjusted


def analyse():
    rows, L = [], ['# Regression time - summary', '',
                   '| Variant | n | Median [s] | 95% CI of the median [s] | Q1-Q3 [s] | Mean [s] | Std. dev. [s] |',
                   '|---|---|---|---|---|---|---|']
    per_job = {}
    for v in load_variants():
        data = [json.load(open(f, encoding='utf-8')) for f in sorted(glob.glob(os.path.join(OUT, f'{v}-*.json')))
                if not f.endswith(f'{v}-0.json')]   # without the warm-up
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
            L.append(f'|  | skipped failed runs: {len(data) - len(ok)} | | | | | |')
        rows += [(v, d['repetition'], d['run_id'], d['wall_clock_seconds']) for d in ok]
        jobs = {}
        for d in ok:
            for j in d['jobs']:
                jobs.setdefault(j['name'], []).append(j['seconds'])
        per_job[v] = {k: statistics.median(x) for k, x in jobs.items()}
    times = {v: [r[3] for r in rows if r[0] == v] for v in load_variants()}
    if len(times.get('W0', [])) > 1:
        tests = {v: mann_whitney(t, times['W0']) for v, t in times.items() if v != 'W0' and len(t) > 1}
        adj = holm({v: x[0] for v, x in tests.items()})
        L += ['', '## Comparison with variant W0', '',
              '| Variant | Median difference [s] | Change [%] | p (Holm) | A12 |', '|---|---|---|---|---|']
        m0 = statistics.median(times['W0'])
        for v, (p, a12) in tests.items():
            m = statistics.median(times[v])
            L.append(f'| {v} | {m - m0:+.0f} | {(m - m0) / m0:+.1%} | {adj[v]:.4f} | {a12:.2f} |')
        L += ['', 'A12 < 0.5 means that the variant is usually faster than W0 (0.5: no difference).']
    L += ['', '## Median duration of the pipeline jobs [s]', '']
    names = sorted({k for x in per_job.values() for k in x})
    L += ['| Variant | ' + ' | '.join(names) + ' |', '|---' * (len(names) + 1) + '|']
    for v, x in per_job.items():
        L.append(f'| {v} | ' + ' | '.join(f'{x[k]:.0f}' if k in x else '–' for k in names) + ' |')
    os.makedirs(os.path.join(EXP, 'results'), exist_ok=True)
    with open(os.path.join(EXP, 'results', 'timing.csv'), 'w', encoding='utf-8') as f:
        f.write('variant,repetition,run_id,seconds\n')
        f.writelines(f'{a},{b},{c},{d}\n' for a, b, c, d in rows)
    open(os.path.join(EXP, 'results', 'timing-summary.md'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    print('\n'.join(L))


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('mode', choices=['run', 'analyze'])
    p.add_argument('--variants', help='e.g. W0,W2 (default: all from variants.json)')
    p.add_argument('--repetitions', type=int, default=25)
    p.add_argument('--ref', help='branch with the code to measure (default: the default branch)')
    p.add_argument('--batch', default='', help='text added to the run title, to tell apart concurrent series')
    p.add_argument('--w6-run-id', default='', help='id of the run whose artifact w6-tests holds the W6 test list')
    p.add_argument('--seed', type=int, default=2026, help='seed of the random order of variants')
    args = p.parse_args()
    run(args) if args.mode == 'run' else analyse()


if __name__ == '__main__':
    main()
