"""Defect detection measurement: every defect of the catalog separately, the full test suite, no stop on failure.

Run from the repository root (needs: .NET SDK, Docker, Node; once: npm ci and
npx playwright install chromium in Tests/WildTracker.UI.Tests):

  python3 experiment/detection.py baseline --repetitions 3   # code without a defect: finds flaky tests
  python3 experiment/detection.py defects                    # all defects of the catalog (resumes an interrupted run)
  python3 experiment/detection.py defects --only D-BL01,D-UI03
  python3 experiment/detection.py status                     # what has already been measured

One run = backend build, unit tests, integration and API tests (Testcontainers),
a fresh Docker Compose stack (empty database and seed data), UI and E2E tests in Chromium without retries.
The result of every run goes to experiment/results/detection/<id>.json; the matrix is built by
detection_matrix.py. Backend tests do not execute frontend code, so for frontend defects
their result is copied from the baseline run (the --full option forces running them).
"""
import argparse
import datetime as dt
import glob
import json
import os
import shutil
import subprocess
import sys
import time
import urllib.request

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import defects  # noqa: E402
from common import EXP, ROOT, UI_DIR, read_playwright, read_trx  # noqa: E402

OUT = os.path.join(EXP, 'results', 'detection')
TMP = os.path.join(EXP, 'results', 'tmp')
URLS = ['http://localhost:5000/health', 'http://localhost:5173']


def sh(cmd, cwd=ROOT, log=None, env=None):
    """Runs a command, appends its output to the log and returns (exit code, seconds)."""
    start = time.monotonic()
    with open(log, 'a', encoding='utf-8') if log else open(os.devnull, 'w') as f:
        f.write(f'\n$ {" ".join(cmd)}\n')
        f.flush()
        code = subprocess.call(cmd, cwd=cwd, stdout=f, stderr=subprocess.STDOUT,
                               env={**os.environ, **(env or {})})
    return code, round(time.monotonic() - start, 1)


def wait_for_stack(timeout=180):
    deadline = time.monotonic() + timeout
    for url in URLS:
        while True:
            try:
                urllib.request.urlopen(url, timeout=5)
                break
            except Exception:
                if time.monotonic() > deadline:
                    return False
                time.sleep(2)
    return True


def run_backend(results, steps, log):
    code, steps['build_backend'] = sh(['dotnet', 'build', 'WildTracker.slnx', '-c', 'Release', '-v', 'q'], log=log)
    if code != 0:
        return 'build_failed'
    for name, project in [('unit', 'Tests/WildTracker.Unit.Tests'),
                          ('integration_api', 'Tests/WildTracker.Integration.Tests')]:
        trx_dir = os.path.join(TMP, name)
        shutil.rmtree(trx_dir, ignore_errors=True)
        _, steps[name] = sh(['dotnet', 'test', project, '--no-build', '-c', 'Release',
                             '--logger', f'trx;LogFileName={name}.trx', '--results-directory', trx_dir], log=log)
        trx = glob.glob(os.path.join(trx_dir, '**', '*.trx'), recursive=True)
        if not trx:
            return f'no_results_{name}'
        for path in trx:
            read_trx(path, results)
    return 'ok'


def run_ui(results, steps, log, workers):
    sh(['docker', 'compose', 'down', '--volumes', '--remove-orphans'], log=log)
    code, steps['stack_up'] = sh(['docker', 'compose', 'up', '--build', '--detach', '--quiet-pull'], log=log)
    try:
        if code != 0:
            return 'stack_build_failed'
        start = time.monotonic()
        if not wait_for_stack():
            return 'stack_not_ready'
        steps['stack_wait'] = round(time.monotonic() - start, 1)
        report = os.path.join(TMP, 'playwright.json')
        if os.path.exists(report):
            os.remove(report)
        cmd = ['npx', 'playwright', 'test', '--project=chromium', '--retries=0', '--reporter=json']
        if workers:
            cmd.append(f'--workers={workers}')
        # CI is deliberately not set: the CI configuration enables retries and a single worker
        _, steps['ui_e2e'] = sh(cmd, cwd=UI_DIR, log=log, env={'PLAYWRIGHT_JSON_OUTPUT_NAME': report, 'CI': ''})
        if not os.path.exists(report):
            return 'no_results_playwright'
        errors = read_playwright(report, results)
        return 'ok' if not errors else 'ok_with_errors'
    finally:
        sh(['docker', 'compose', 'down', '--volumes', '--remove-orphans'], log=log)


def one_run(defect, args, baseline_backend):
    """One full run of the tests for the code with a defect (or without one when defect is None)."""
    os.makedirs(TMP, exist_ok=True)
    os.makedirs(OUT, exist_ok=True)   # the log is written before the first result is saved
    log = os.path.join(OUT, f'{defect["id"] if defect else "baseline"}.log')
    results, steps, status = {}, {}, {}
    frontend_only = defect is not None and defect['file'].startswith('frontend/')
    if frontend_only and not args.full and baseline_backend:
        for k, v in baseline_backend.items():
            results[k] = dict(v, inherited=True)
        status['backend'] = 'inherited_from_baseline'
    else:
        status['backend'] = run_backend(results, steps, log)
    status['ui'] = run_ui(results, steps, log, args.workers)
    return {'status': status, 'steps_seconds': steps, 'tests': results}


def baseline_backend_results():
    path = os.path.join(OUT, 'baseline.json')
    if not os.path.exists(path):
        return None
    runs = json.load(open(path, encoding='utf-8'))['runs']
    first = runs[0]['tests']
    return {k: v for k, v in first.items() if v['level'] in ('unit', 'integration', 'api')}


def save(name, payload):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, f'{name}.json')
    tmp = path + '.part'
    json.dump(payload, open(tmp, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    os.replace(tmp, path)


def measure(defect, args, baseline_backend):
    started = dt.datetime.now().isoformat(timespec='seconds')
    runs = []
    for i in range(args.repetitions):
        t0 = time.monotonic()
        run = one_run(defect, args, baseline_backend)
        run['seconds'] = round(time.monotonic() - t0, 1)
        runs.append(run)
        failed = sum(1 for t in run['tests'].values() if t['status'] == 'failed')
        print(f'  repetition {i + 1}/{args.repetitions}: {len(run["tests"])} tests, '
              f'{failed} failures, {run["status"]}, {run["seconds"]:.0f} s', flush=True)
    return {'defect': defect['id'] if defect else None, 'started': started,
            'finished': dt.datetime.now().isoformat(timespec='seconds'), 'runs': runs}


def check_prerequisites():
    missing = [tool for tool in ('dotnet', 'docker', 'npx') if shutil.which(tool) is None]
    if missing:
        sys.exit('Missing tools: ' + ', '.join(missing))
    if not os.path.isdir(os.path.join(UI_DIR, 'node_modules')):
        sys.exit('First: cd Tests/WildTracker.UI.Tests && npm ci && npx playwright install chromium')
    if os.path.exists(defects.STATE):
        print('Found a defect left injected by a previous run; restoring the code.')
        defects.revert()
    if not defects.check():
        sys.exit('The defect catalog does not match the code (details above).')


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('mode', choices=['baseline', 'defects', 'status'])
    p.add_argument('--repetitions', type=int, default=None,
                   help='number of runs per defect (default 1) or for the baseline code (default 3)')
    p.add_argument('--only', help='defect IDs separated by commas')
    p.add_argument('--redo', action='store_true', help='measure again the defects that already have a result')
    p.add_argument('--full', action='store_true', help='run backend tests also for frontend defects')
    p.add_argument('--workers', type=int, help='number of Playwright workers (default: from the configuration)')
    args = p.parse_args()

    catalog = defects.load()
    if args.mode == 'status':
        done = {os.path.basename(f)[:-5] for f in glob.glob(os.path.join(OUT, '*.json'))}
        print('baseline:', 'present' if 'baseline' in done else 'MISSING')
        todo = [d['id'] for d in catalog if d['id'] not in done]
        print(f'defects: {len(catalog) - len(todo)}/{len(catalog)} measured')
        if todo:
            print('to measure:', ', '.join(todo))
        return

    check_prerequisites()
    if args.mode == 'baseline':
        args.repetitions = args.repetitions or 3
        print('Code without a defect')
        save('baseline', measure(None, args, None))
        return

    args.repetitions = args.repetitions or 1
    baseline = baseline_backend_results()
    if baseline is None:
        sys.exit('First measure the code without a defect: detection.py baseline')
    chosen = catalog
    if args.only:
        ids = [x.strip() for x in args.only.split(',')]
        chosen = [d for d in catalog if d['id'] in ids]
    for n, d in enumerate(chosen, 1):
        if not args.redo and os.path.exists(os.path.join(OUT, f'{d["id"]}.json')):
            continue
        print(f'[{n}/{len(chosen)}] {d["id"]}: {d["description"]}', flush=True)
        defects.apply(d['id'])
        try:
            save(d['id'], measure(d, args, baseline))
        finally:
            defects.revert()


if __name__ == '__main__':
    main()
