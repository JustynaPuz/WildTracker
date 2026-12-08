"""Skład wariantów W1–W5 wyznaczany regułą z macierzy wymagań (wynik: experiment/warianty/W*.json).

  python3 experiment/wyodrebnij_testy.py && python3 experiment/mapuj_wymagania.py > experiment/macierz-wymagan.md
  python3 experiment/buduj_warianty.py

Reguła konstrukcji (ta sama dla każdego wariantu):
  1. wariant zawiera wszystkie testy swoich poziomów dominujących,
  2. następnie jest uzupełniany testami pozostałych poziomów tylko tak, aby sprawdzał wszystkie wymagania,
     które sprawdza pełny zbiór testów (W0). Uzupełnienie wybierane jest zachłannie: w każdym kroku test,
     który sprawdza najwięcej jeszcze niesprawdzonych wymagań; przy remisie test poziomu wcześniejszego
     w kolejności uzupełniania, a potem test o mniejszej liczbie przypadków i nazwie wcześniejszej alfabetycznie.
Dzięki temu wszystkie warianty sprawdzają ten sam zakres wymagań, a różnią się rozkładem testów między poziomy.
"""
import csv
import json
import os
import re
import sys
from collections import Counter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from wspolne import EXP, LEVELS, ROOT  # noqa: E402

# poziomy dominujące i kolejność, w jakiej dobierane są testy uzupełniające
STRATEGIE = {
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
            sys.exit(f'Nie rozpoznano przestrzeni nazw lub klasy {cls} w {path}')
        cache[path] = m.group(1)
    return cache[path]


def test_id(row):
    """Identyfikator jak w macierzy wykrywalności i w wariant.py."""
    if row['level'] in ('ui', 'e2e'):
        return f"{row['file']} › {row['name']}"
    path = os.path.join(ROOT, 'Tests', row['file'])
    cls = os.path.splitext(os.path.basename(row['file']))[0]
    return f"{namespace_of(path)}.{cls}.{row['name']}"


def load():
    rows = list(csv.DictReader(open(os.path.join(EXP, 'testy-wymagania.csv'), encoding='utf-8')))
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
            sys.exit('Nie da się pokryć wszystkich wymagań: ' + ', '.join(sorted(target - covered)))
        chosen.add(best)
        covered |= tests[best]['reqs']
    return chosen, covered, target


def main():
    tests = load()
    out_dir = os.path.join(EXP, 'warianty')
    os.makedirs(out_dir, exist_ok=True)
    summary = ['| Wariant | ' + ' | '.join(LEVELS) + ' | Razem | Wymagania |', '|---' * (len(LEVELS) + 3) + '|']
    all_counts = Counter(x['level'] for x in tests.values())
    summary.append('| W0 | ' + ' | '.join(str(all_counts[l]) for l in LEVELS) + f' | {len(tests)} | 20/20 |')
    for name, (dominant, order) in STRATEGIE.items():
        chosen, covered, target = build(tests, dominant, order)
        by_level = {l: sorted(t for t in chosen if tests[t]['level'] == l) for l in LEVELS}
        extra = {l: v for l, v in by_level.items() if l not in dominant and v}
        # "*" = cały poziom (wybierany filtrem poziomu, bez wyliczania testów)
        listed = {l: ('*' if l in dominant else v) for l, v in by_level.items()}
        json.dump({'wariant': name, 'poziomy_dominujace': dominant, 'uzupelnienie': order, 'testy': listed},
                  open(os.path.join(out_dir, f'{name}.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
        c = Counter(tests[t]['level'] for t in chosen)
        summary.append(f'| {name} | ' + ' | '.join(str(c[l]) for l in LEVELS) +
                       f' | {len(chosen)} | {len(covered)}/{len(target)} |')
        for l, v in extra.items():
            for t in v:
                print(f'{name} uzupełnienie [{l}]: {t}  ->  {" ".join(sorted(tests[t]["reqs"]))}')
    open(os.path.join(out_dir, 'sklad-wariantow.md'), 'w', encoding='utf-8').write(
        '# Skład wariantów (liczba metod testowych)\n\n' + '\n'.join(summary) + '\n')
    print('\n'.join(summary))


if __name__ == '__main__':
    main()
