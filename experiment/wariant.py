"""Argumenty uruchomienia testów dla wybranego wariantu (używane przez workflow eksperyment-czas.yml).

  python3 experiment/wariant.py W2 poziomy               # np. unit=true ... e2e=false (do $GITHUB_OUTPUT)
  python3 experiment/wariant.py W2 dotnet api            # argumenty dotnet test, po jednym w wierszu
  python3 experiment/wariant.py W2 playwright lista.txt  # plik dla --test-list; wypisuje liczbę testów

Wariant z listą testów (np. W6) ogranicza każdy poziom do testów z listy; testy .NET wybierane są
wtedy wyrażeniem NUnit.Where (klasa i metoda), a testy Playwright opcją --test-list.
"""
import json
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from wspolne import EXP, LEVELS, SETUP_FILE, UI_DIR, level_of, load_variants, playwright_tests  # noqa: E402

NAMESPACE = {'integration': 'WildTracker.Integration.Tests.Persistence', 'api': 'WildTracker.Integration.Tests.API'}


def selection(variant):
    """None = cały poziom; zbiór = tylko te testy; pusty zbiór = poziom pominięty."""
    sel = {lvl: (None if lvl in variant['poziomy'] else set()) for lvl in LEVELS}
    if variant.get('lista_testow'):
        path = os.path.join(EXP, variant['lista_testow'])
        if not os.path.exists(path):
            sys.exit(f'Brak pliku {path}: najpierw wyznacz listę testów wariantu.')
        data = json.load(open(path, encoding='utf-8'))['testy']
        # "*" oznacza cały poziom
        sel = {lvl: (None if data.get(lvl) == '*' else set(data.get(lvl, []))) for lvl in LEVELS}
    return sel


def dotnet_args(sel, level):
    chosen = sel[level]
    args = []
    if chosen is None:
        if level in NAMESPACE:
            args = ['--filter', f'FullyQualifiedName~{NAMESPACE[level]}']
        return args
    if not chosen:
        sys.exit(f'Poziom {level} nie należy do wariantu.')
    parts = []
    for test_id in sorted(chosen):
        cls, method = test_id.rsplit('.', 1)
        parts.append(f'(class == {cls} && method == {method})')
    return ['--', 'NUnit.Where=' + ' || '.join(parts)]


def playwright_list(sel, out):
    listing = subprocess.run(['npx', 'playwright', 'test', '--list', '--reporter=json', '--project=chromium'],
                             cwd=UI_DIR, capture_output=True, text=True, env={**os.environ, 'CI': ''})
    tests = [t for t, proj, _, _ in playwright_tests(json.loads(listing.stdout)) if proj == 'chromium']
    chosen = [t for t in tests if not t.startswith(SETUP_FILE)
              and (sel[level_of(t)] is None or t in sel[level_of(t)])
              and sel[level_of(t)] != set()]
    with open(out, 'w', encoding='utf-8') as f:
        f.write(''.join(t + '\n' for t in chosen))
    return len(chosen)


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    name, what = sys.argv[1], sys.argv[2]
    variants = load_variants()
    if name not in variants:
        sys.exit(f'Nieznany wariant {name}; dostępne: {", ".join(variants)}')
    sel = selection(variants[name])
    if what == 'poziomy':
        for lvl in LEVELS:
            print(f'{lvl}={"false" if sel[lvl] == set() else "true"}')
    elif what == 'dotnet':
        print('\n'.join(dotnet_args(sel, sys.argv[3])))
    elif what == 'playwright':
        print(playwright_list(sel, sys.argv[3]))
    else:
        sys.exit(__doc__)


if __name__ == '__main__':
    main()
