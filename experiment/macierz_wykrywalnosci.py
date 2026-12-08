"""Macierz wykrywalności test × defekt i jej podsumowanie (z wyników wykrywalnosc.py).

  python3 experiment/macierz_wykrywalnosci.py

Reguły:
  * test jest stabilny, jeśli we wszystkich uruchomieniach kodu bez defektu zakończył się powodzeniem;
    testy niestabilne są wyłączone z macierzy (lista w podsumowaniu),
  * test wykrywa defekt, jeśli jest stabilny i we wszystkich uruchomieniach z tym defektem zakończył się
    niepowodzeniem (test pominięty lub niewykonany nie wykrywa defektu),
  * skuteczność wariantu E(S) = liczba defektów wykrytych przez co najmniej jeden test wariantu / liczba defektów.

Wyniki w experiment/wyniki/:
  macierz-wykrywalnosci.csv   wiersze: testy (identyfikator, poziom, mediana czasu), kolumny: defekty, 0/1
  czasy-testow.json           mediana czasu każdego testu z uruchomień bazowych
  wykrywalnosc.json           dla każdego defektu: testy i poziomy, które go wykryły
  wykrywalnosc-podsumowanie.md
"""
import csv
import json
import os
import statistics
import sys
from collections import Counter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from wspolne import EXP, LEVEL_NAMES, LEVELS, SETUP_FILE, load_variants  # noqa: E402

RES = os.path.join(EXP, 'wyniki')
SRC = os.path.join(RES, 'wykrywalnosc')


def load(name):
    return json.load(open(os.path.join(SRC, f'{name}.json'), encoding='utf-8'))


def in_variant(test_id, level, variant, lists):
    if test_id.startswith(SETUP_FILE):   # logowanie wykonuje się przed każdym testem UI i E2E
        return bool({'ui', 'e2e'} & set(variant['poziomy']))
    if level not in variant['poziomy']:
        return False
    chosen = lists.get(level)
    return chosen is None or test_id in chosen


def variant_lists(variant):
    """Warianty z listą testów (np. W6) ograniczają poziom do testów z pliku; pozostałe biorą cały poziom."""
    path = variant.get('lista_testow')
    if not path:
        return {}
    full = os.path.join(EXP, path)
    if not os.path.exists(full):
        return None
    data = json.load(open(full, encoding='utf-8'))
    # "*" oznacza cały poziom
    return {lvl: (None if data['testy'].get(lvl) == '*' else set(data['testy'].get(lvl, []))) for lvl in LEVELS}


def requirement_map():
    """Wymagania sprawdzane przez test (z testy-wymagania.csv); klucz jak identyfikator testu."""
    path = os.path.join(EXP, 'testy-wymagania.csv')
    out = {}
    if not os.path.exists(path):
        return out
    for row in csv.DictReader(open(path, encoding='utf-8')):
        if row['level'] in ('ui', 'e2e'):
            key = f"{row['file']} › {row['name']}"
        else:   # klasa testowa nazywa się jak plik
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
    if not os.path.exists(os.path.join(SRC, 'bazowy.json')):
        sys.exit('Brak wyników bazowych (wykrywalnosc.py bazowy).')
    base_runs = load('bazowy')['runs']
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
    with open(os.path.join(RES, 'macierz-wykrywalnosci.csv'), 'w', newline='', encoding='utf-8') as f:
        w = csv.writer(f)
        w.writerow(['test', 'poziom', 'czas_s'] + [d['id'] for d in measured])
        for t in stable:
            w.writerow([t, level[t], f'{times[t]:.3f}'] + [int(t in detect[d['id']]) for d in measured])
    json.dump({t: {'poziom': level[t], 'czas_s': times[t]} for t in stable},
              open(os.path.join(RES, 'czasy-testow.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    per_defect = {}
    for d in measured:
        lv = sorted({level[t] for t in detect[d['id']]}, key=LEVELS.index)
        per_defect[d['id']] = {'kategoria': d['category'], 'waga': d['severity'], 'poziomy': lv,
                               'najnizszy_poziom': lv[0] if lv else None, 'testy': detect[d['id']]}
    json.dump(per_defect, open(os.path.join(RES, 'wykrywalnosc.json'), 'w', encoding='utf-8'),
              ensure_ascii=False, indent=1)

    # ── podsumowanie ──────────────────────────────────────────────────────
    L = ['# Wykrywalność defektów — podsumowanie', '',
         f'Defekty zmierzone: {len(measured)}/{len(defects)}; uruchomienia bazowe: {len(base_runs)}; '
         f'testy stabilne: {len(stable)}; niestabilne (wyłączone): {len(unstable)}.', '']
    found = [d for d in measured if detect[d['id']]]
    L.append(f'Defekty wykryte przez pełny zbiór testów: {len(found)}/{len(measured)}.')
    L += ['', '## Liczba testów i defektów wykrytych na każdym poziomie', '',
          '| Poziom | Testy | Defekty wykryte | Defekty wykryte tylko na tym poziomie |', '|---|---|---|---|']
    for lvl in LEVELS:
        n_tests = sum(1 for t in stable if level[t] == lvl)
        n_det = sum(1 for d in measured if lvl in per_defect[d['id']]['poziomy'])
        only = sum(1 for d in measured if per_defect[d['id']]['poziomy'] == [lvl])
        L.append(f'| {LEVEL_NAMES[lvl]} | {n_tests} | {n_det} | {only} |')

    L += ['', '## Najniższy poziom wykrycia w kategoriach defektów', '',
          '| Kategoria | ' + ' | '.join(LEVEL_NAMES[l] for l in LEVELS) + ' | niewykryte |',
          '|---' * (len(LEVELS) + 2) + '|']
    for cat, name in categories.items():
        c = Counter(per_defect[d['id']]['najnizszy_poziom'] for d in measured if d['category'] == cat)
        L.append(f'| {name} | ' + ' | '.join(str(c[l]) for l in LEVELS) + f' | {c[None]} |')

    L += ['', '## Skuteczność wariantów (z macierzy, bez ponownego uruchamiania)', '',
          '| Wariant | Poziomy | Testy | Wykryte defekty | E(S) | Pokryte wymagania | Suma czasów testów [s] |',
          '|---|---|---|---|---|---|---|']
    req_map = requirement_map()
    all_reqs = set().union(*req_map.values()) if req_map else set()
    no_reqs = [t for t in stable if not reqs_of(t, req_map) and not t.startswith(SETUP_FILE)]
    for name, v in load_variants().items():
        lists = variant_lists(v)
        if lists is None:
            L.append(f'| {name} | {", ".join(v["poziomy"])} | lista testów jeszcze nie istnieje | | | |')
            continue
        chosen = [t for t in stable if in_variant(t, level[t], v, lists)]
        hit = sum(1 for d in measured if set(detect[d['id']]) & set(chosen))
        e = hit / len(measured) if measured else 0
        covered = set().union(*(reqs_of(t, req_map) for t in chosen)) if chosen else set()
        missing = sorted(all_reqs - covered)
        cov = f'{len(covered)}/{len(all_reqs)}' + (f' (brak: {", ".join(missing)})' if missing else '')
        L.append(f'| {name} | {", ".join(LEVEL_NAMES[l] for l in v["poziomy"])} | {len(chosen)} | '
                 f'{hit}/{len(measured)} | {e:.1%} | {cov} | {sum(times[t] for t in chosen):.1f} |')
    if no_reqs:
        L += ['', f'Testy bez przypisanych wymagań (sprawdź testy-wymagania.csv): {len(no_reqs)}.']
    L += ['', 'Suma czasów testów nie jest czasem regresji: nie obejmuje budowania, uruchamiania środowiska '
          'ani równoległości zadań pipeline’u. Czas regresji mierzy workflow eksperyment-czas.yml.']

    only_top = [d for d in measured if per_defect[d['id']]['poziomy']
                and set(per_defect[d['id']]['poziomy']) <= {'ui', 'e2e'}]
    L += ['', f'## Defekty wykrywane wyłącznie przez testy UI lub E2E ({len(only_top)})', '']
    L += [f'- {d["id"]}: {d["description"]} ({", ".join(per_defect[d["id"]]["poziomy"])})' for d in only_top] or ['- brak']
    missed = [d for d in measured if not detect[d['id']]]
    L += ['', f'## Defekty niewykryte przez żaden test ({len(missed)})', '']
    L += [f'- {d["id"]}: {d["description"]}' for d in missed] or ['- brak']
    if unstable:
        L += ['', '## Testy niestabilne w uruchomieniach bazowych', ''] + [f'- `{t}`' for t in unstable]
    if problems:
        L += ['', '## Uruchomienia z problemami (do sprawdzenia w logach)', '']
        L += [f'- {k}: {v}' for k, v in problems.items()]
    open(os.path.join(RES, 'wykrywalnosc-podsumowanie.md'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    print('\n'.join(L[:4]))
    print(f'Zapisano wyniki w {RES}')


if __name__ == '__main__':
    main()
