"""Pomiar wykrywalności defektów: każdy defekt z katalogu osobno, pełny zbiór testów, bez przerywania na błędzie.

Uruchamiać z katalogu głównego repozytorium (potrzebne: .NET SDK, Docker, Node; raz: npm ci i
npx playwright install chromium w Tests/WildTracker.UI.Tests):

  python3 experiment/wykrywalnosc.py bazowy --powtorzenia 3   # kod bez defektu: wykrywa niestabilne testy
  python3 experiment/wykrywalnosc.py defekty                  # wszystkie defekty z katalogu (wznawia przerwane)
  python3 experiment/wykrywalnosc.py defekty --tylko D-BL01,D-UI03
  python3 experiment/wykrywalnosc.py stan                     # co jest już zmierzone

Jedno uruchomienie = build backendu, testy jednostkowe, testy integracyjne i API (Testcontainers),
świeży stos Docker Compose (pusta baza i dane startowe), testy UI i E2E w Chromium bez ponowień.
Wynik każdego uruchomienia trafia do experiment/wyniki/wykrywalnosc/<id>.json; macierz buduje
macierz_wykrywalnosci.py. Testy backendu nie wykonują kodu frontendu, więc dla defektów we frontendzie
ich wynik jest przepisywany z uruchomienia bazowego (opcja --pelne wymusza ich wykonanie).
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
import defekty  # noqa: E402
from wspolne import EXP, ROOT, UI_DIR, read_playwright, read_trx  # noqa: E402

OUT = os.path.join(EXP, 'wyniki', 'wykrywalnosc')
TMP = os.path.join(EXP, 'wyniki', 'tmp')
URLS = ['http://localhost:5000/health', 'http://localhost:5173']


def sh(cmd, cwd=ROOT, log=None, env=None):
    """Uruchamia polecenie, zapisuje wyjście do logu i zwraca (kod wyjścia, sekundy)."""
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
        # CI nie jest ustawione celowo: konfiguracja dla CI włącza ponowienia i jeden proces roboczy
        _, steps['ui_e2e'] = sh(cmd, cwd=UI_DIR, log=log, env={'PLAYWRIGHT_JSON_OUTPUT_NAME': report, 'CI': ''})
        if not os.path.exists(report):
            return 'no_results_playwright'
        errors = read_playwright(report, results)
        return 'ok' if not errors else 'ok_with_errors'
    finally:
        sh(['docker', 'compose', 'down', '--volumes', '--remove-orphans'], log=log)


def one_run(defect, args, baseline_backend):
    """Jedno pełne uruchomienie testów dla kodu z defektem (lub bez, gdy defect is None)."""
    os.makedirs(TMP, exist_ok=True)
    log = os.path.join(OUT, f'{defect["id"] if defect else "bazowy"}.log')
    results, steps, status = {}, {}, {}
    frontend_only = defect is not None and defect['file'].startswith('frontend/')
    if frontend_only and not args.pelne and baseline_backend:
        for k, v in baseline_backend.items():
            results[k] = dict(v, inherited=True)
        status['backend'] = 'inherited_from_baseline'
    else:
        status['backend'] = run_backend(results, steps, log)
    status['ui'] = run_ui(results, steps, log, args.workers)
    return {'status': status, 'steps_seconds': steps, 'tests': results}


def baseline_backend_results():
    path = os.path.join(OUT, 'bazowy.json')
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
    for i in range(args.powtorzenia):
        t0 = time.monotonic()
        run = one_run(defect, args, baseline_backend)
        run['seconds'] = round(time.monotonic() - t0, 1)
        runs.append(run)
        failed = sum(1 for t in run['tests'].values() if t['status'] == 'failed')
        print(f'  powtórzenie {i + 1}/{args.powtorzenia}: {len(run["tests"])} testów, '
              f'{failed} niepowodzeń, {run["status"]}, {run["seconds"]:.0f} s', flush=True)
    return {'defect': defect['id'] if defect else None, 'started': started,
            'finished': dt.datetime.now().isoformat(timespec='seconds'), 'runs': runs}


def check_prerequisites():
    missing = [tool for tool in ('dotnet', 'docker', 'npx') if shutil.which(tool) is None]
    if missing:
        sys.exit('Brak narzędzi: ' + ', '.join(missing))
    if not os.path.isdir(os.path.join(UI_DIR, 'node_modules')):
        sys.exit('Najpierw: cd Tests/WildTracker.UI.Tests && npm ci && npx playwright install chromium')
    if os.path.exists(defekty.STATE):
        print('Znaleziono niecofnięty defekt z poprzedniego uruchomienia; przywracam kod.')
        defekty.revert()
    if not defekty.check():
        sys.exit('Katalog defektów nie pasuje do kodu (szczegóły wyżej).')


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('tryb', choices=['bazowy', 'defekty', 'stan'])
    p.add_argument('--powtorzenia', type=int, default=None,
                   help='liczba uruchomień na defekt (domyślnie 1) lub dla kodu bazowego (domyślnie 3)')
    p.add_argument('--tylko', help='lista identyfikatorów defektów, rozdzielonych przecinkami')
    p.add_argument('--od-nowa', action='store_true', help='mierz ponownie defekty, które mają już wynik')
    p.add_argument('--pelne', action='store_true', help='testy backendu także dla defektów we frontendzie')
    p.add_argument('--workers', type=int, help='liczba procesów Playwrighta (domyślnie wg konfiguracji)')
    args = p.parse_args()

    catalog = defekty.load()
    if args.tryb == 'stan':
        done = {os.path.basename(f)[:-5] for f in glob.glob(os.path.join(OUT, '*.json'))}
        print('bazowy:', 'jest' if 'bazowy' in done else 'BRAK')
        todo = [d['id'] for d in catalog if d['id'] not in done]
        print(f'defekty: {len(catalog) - len(todo)}/{len(catalog)} zmierzonych')
        if todo:
            print('do zmierzenia:', ', '.join(todo))
        return

    check_prerequisites()
    if args.tryb == 'bazowy':
        args.powtorzenia = args.powtorzenia or 3
        print('Kod bez defektu')
        save('bazowy', measure(None, args, None))
        return

    args.powtorzenia = args.powtorzenia or 1
    baseline = baseline_backend_results()
    if baseline is None:
        sys.exit('Najpierw zmierz kod bez defektu: wykrywalnosc.py bazowy')
    chosen = catalog
    if args.tylko:
        ids = [x.strip() for x in args.tylko.split(',')]
        chosen = [d for d in catalog if d['id'] in ids]
    for n, d in enumerate(chosen, 1):
        if not args.od_nowa and os.path.exists(os.path.join(OUT, f'{d["id"]}.json')):
            continue
        print(f'[{n}/{len(chosen)}] {d["id"]}: {d["description"]}', flush=True)
        defekty.apply(d['id'])
        try:
            save(d['id'], measure(d, args, baseline))
        finally:
            defekty.revert()


if __name__ == '__main__':
    main()
