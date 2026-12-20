"""Tables, figures and values for chapter 6 of the thesis, generated from the experiment results.

  python3 experiment/results_latex.py                         # writes to experiment/results/latex
  python3 experiment/results_latex.py --out ~/Desktop/OKNO/Magisterska/Latex/EE-dyplom/wyniki

Needs the results of: detection_matrix.py (results/detection-matrix.csv, detection.json),
timing.py (results/timing/*.json) and optionally select_tests.py (results/selection.json).
Missing data is skipped; a file that cannot be created is not written and the chapter then shows a TODO.
The text inside the generated LaTeX (captions, headers) is Polish on purpose: it goes into the thesis.

Output files (to be included with \\input in chapter 6):
  values.tex              macros with single values for the text, e.g. \\wtEWzero, \\wtTWzero
  tab-time.tex            execution time of the variants and the comparison with W0
  tab-jobs.tex            median duration of the pipeline jobs in the variants
  tab-effectiveness.tex   effectiveness, the detection-preservation condition, slipping defects, requirement coverage
  tab-categories.tex      effectiveness of the variants in defect categories
  tab-level.tex           lowest detection level in defect categories (all tests)
  tab-ui-only.tex         defects detected only by UI or E2E tests
  tab-undetected.tex      defects detected by no test
  tab-unstable.tex        unstable tests
  tab-w6.tex              cross-validation of the test selection methods and the time of W6
  fig-time.tex            box plot of the execution time (pgfplots)
  fig-pareto.tex          time vs. effectiveness: variants and the Pareto front of the ILP model (pgfplots)
The figures need in the preamble: \\usepackage{pgfplots} \\usepgfplotslibrary{statistics} \\pgfplotsset{compat=1.17}
"""
import argparse
import csv
import glob
import json
import os
import statistics
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import EXP, LEVEL_NAMES, LEVELS, SETUP_FILE, load_variants  # noqa: E402
from detection_matrix import in_variant, reqs_of, requirement_map, variant_lists  # noqa: E402
from timing import bootstrap_ci, holm, mann_whitney  # noqa: E402

RES = os.path.join(EXP, 'results')
# level names in the Polish text of the generated thesis tables (common.LEVEL_NAMES is English)
LEVEL_NAMES = {'unit': 'jednostkowe', 'integration': 'integracyjne', 'api': 'API', 'ui': 'UI', 'e2e': 'E2E'}
SRC_TEXT = 'Źródło: opracowanie własne na podstawie wyników eksperymentu.'
SRC = '{\\footnotesize ' + SRC_TEXT + '}'


# ── formatting ───────────────────────────────────────────────────────────
def num(x, d=0):
    """A number in Polish notation (decimal comma)."""
    s = f'{x:,.{d}f}'.replace(',', ' ').replace('.', ',')
    return s.replace(' ', '\\,')


def pct(x, d=1):
    return num(100 * x, d) + '\\%'


def pp(x, d=1):
    sign = '+' if x > 0 else ('$-$' if x < 0 else '')
    return sign + num(abs(100 * x), d) + '~p.p.'


def signed(x, d=0):
    return ('+' if x > 0 else ('$-$' if x < 0 else '')) + num(abs(x), d)


def tex(s):
    for a, b in [('\\', '\\textbackslash{}'), ('&', '\\&'), ('%', '\\%'), ('_', '\\_'), ('#', '\\#'), ('$', '\\$')]:
        s = s.replace(a, b)
    return s


def table(caption, label, spec, header, rows, note=None, size='\\small'):
    out = ['\\begin{table}[htbp]', '\\centering', f'\\caption{{{caption}}}', f'\\label{{{label}}}', size,
           f'\\begin{{tabular}}{{{spec}}}', '\\hline', ' & '.join(f'\\textbf{{{h}}}' for h in header) + ' \\\\',
           '\\hline']
    out += [' & '.join(str(c) for c in r) + ' \\\\' for r in rows]
    source = '{\\footnotesize ' + SRC_TEXT + (f' {note}' if note else '') + '}'
    out += ['\\hline', '\\end{tabular}', '\\vspace{1ex}', '', source, '\\end{table}']
    return '\n'.join(out) + '\n'


# ── data ───────────────────────────────────────────────────────────────────
def load_detection():
    path = os.path.join(RES, 'detection-matrix.csv')
    if not os.path.exists(path):
        return None
    rows = list(csv.reader(open(path, encoding='utf-8')))
    defects = rows[0][3:]
    tests = {r[0]: {'level': r[1], 'time': float(r[2]), 'detects': {d for d, v in zip(defects, r[3:]) if v == '1'}}
             for r in rows[1:]}
    return tests, defects


def load_times():
    out = {}
    for f in glob.glob(os.path.join(RES, 'timing', '*.json')):
        d = json.load(open(f, encoding='utf-8'))
        if str(d.get('repetition')) == '0' or not d.get('all_passed'):
            continue
        out.setdefault(d['variant'], []).append(d)
    return out


def lowest(levels):
    return min(levels, key=LEVELS.index) if levels else None


# ── generation ────────────────────────────────────────────────────────────
def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--out', default=os.path.join(RES, 'latex'))
    ap.add_argument('--delta', type=float, default=0.05)
    args = ap.parse_args()
    out_dir = os.path.expanduser(args.out)
    os.makedirs(out_dir, exist_ok=True)
    written, macros = [], []

    def save(name, text):
        open(os.path.join(out_dir, name), 'w', encoding='utf-8').write(text)
        written.append(name)

    def macro(name, value):
        macros.append(f'\\newcommand{{\\wt{name}}}{{{value}}}')

    variants = load_variants()
    catalog = json.load(open(os.path.join(EXP, 'defects.json'), encoding='utf-8'))
    cats, cat_of = catalog['categories'], {d['id']: d['category'] for d in catalog['defects']}
    desc = {d['id']: d['description'] for d in catalog['defects']}

    # ── effectiveness ──
    det = load_detection()
    E, chosen_of, found_of, low_of = {}, {}, {}, {}
    if det:
        tests, defects = det
        req_map = requirement_map()
        all_reqs = set().union(*req_map.values()) if req_map else set()
        for name, v in variants.items():
            lists = variant_lists(v)
            if lists is None:
                continue
            chosen = [t for t, x in tests.items() if in_variant(t, x['level'], v, lists)]
            found = {}
            for t in chosen:
                for d in tests[t]['detects']:
                    found.setdefault(d, set()).add(tests[t]['level'])
            chosen_of[name], found_of[name] = chosen, found
            low_of[name] = {d: lowest(lv) for d, lv in found.items()}
            E[name] = len(found) / len(defects)
            covered = set().union(*(reqs_of(t, req_map) for t in chosen)) if chosen else set()
            n_tests = sum(1 for t in chosen if not t.startswith(SETUP_FILE))
            variants[name]['_info'] = (n_tests, len(covered), len(all_reqs))
        macro('DefectCount', len(defects))
        if 'W0' in E:
            e0 = E['W0']
            macro('DetectedWzero', len(found_of['W0']))
            rows = []
            for name in E:
                n_tests, cov, nreq = variants[name]['_info']
                slip = sum(1 for d, lv in low_of[name].items()
                           if LEVELS.index(lv) > LEVELS.index(low_of['W0'][d]))
                ok = 'tak' if E[name] >= e0 - args.delta - 1e-9 else 'nie'
                rows.append([name, n_tests, f'{len(found_of[name])}/{len(defects)}', pct(E[name]),
                             pp(E[name] - e0) if name != 'W0' else '--', ok, slip, f'{cov}/{nreq}'])
                macro(f'E{roman(name)}', pct(E[name]))
                macro(f'Slipping{roman(name)}', slip)
            save('tab-effectiveness.tex', table(
                'Skuteczność wykrywania defektów w~badanych wariantach', 'tab:wyn-skutecznosc',
                '|l|r|r|r|r|c|r|r|',
                ['Wariant', 'Testy', 'Wykryte', '$E(S)$', 'Zmiana', f'$\\delta={num(100 * args.delta)}$~p.p.',
                 'Przenik.', 'Wymagania'], rows,
                'Zmiana: różnica skuteczności względem W0. Przenik.: defekty przenikające, czyli wykryte na wyższym '
                'poziomie niż najniższy poziom wykrycia w~W0.'))

            # categories x variants
            rows = []
            for k, cname in cats.items():
                ids = [d for d in defects if cat_of.get(d) == k]
                rows.append([cname] + [f'{sum(1 for d in ids if d in found_of[n])}/{len(ids)}' for n in E])
            save('tab-categories.tex', table(
                'Liczba wykrytych defektów w~kategoriach w~badanych wariantach', 'tab:wyn-kategorie',
                '|l|' + 'r|' * len(E), ['Kategoria'] + list(E), rows, size='\\footnotesize'))

            # lowest detection level (W0)
            rows = []
            for k, cname in cats.items():
                ids = [d for d in defects if cat_of.get(d) == k]
                counts = [sum(1 for d in ids if low_of['W0'].get(d) == lvl) for lvl in LEVELS]
                rows.append([cname] + counts + [sum(1 for d in ids if d not in found_of['W0'])])
            tot = [sum(r[i] for r in rows) for i in range(1, len(LEVELS) + 2)]
            rows.append(['\\textbf{Razem}'] + [f'\\textbf{{{x}}}' for x in tot])
            word = {'unit': 'Unit', 'integration': 'Integration', 'api': 'Api', 'ui': 'Ui', 'e2e': 'E2e'}
            for lvl, x in zip(LEVELS, tot):
                macro(f'Lowest{word[lvl]}', x)
            save('tab-level.tex', table(
                'Najniższy poziom wykrycia defektów w~kategoriach (wszystkie testy)', 'tab:wyn-poziom',
                '|l|' + 'r|' * (len(LEVELS) + 1), ['Kategoria'] + [LEVEL_NAMES[l] for l in LEVELS] + ['niewykryte'],
                rows, size='\\footnotesize'))

            only_top = [d for d in defects if d in found_of['W0'] and set(found_of['W0'][d]) <= {'ui', 'e2e'}]
            macro('OnlyUI', len(only_top))
            if only_top:
                save('tab-ui-only.tex', table(
                    'Defekty wykrywane wyłącznie przez testy UI lub E2E', 'tab:wyn-tylko-ui',
                    '|l|p{0.62\\textwidth}|l|',
                    ['ID', 'Opis', 'Poziomy'],
                    [[d, tex(desc[d]), ', '.join(LEVEL_NAMES[l] for l in sorted(found_of['W0'][d], key=LEVELS.index))]
                     for d in only_top], size='\\footnotesize'))
            missed = [d for d in defects if d not in found_of['W0']]
            macro('Undetected', len(missed))
            if missed:
                save('tab-undetected.tex', table(
                    'Defekty niewykryte przez żaden test', 'tab:wyn-niewykryte', '|l|p{0.75\\textwidth}|',
                    ['ID', 'Opis'], [[d, tex(desc[d])] for d in missed], size='\\footnotesize'))

    # ── unstable tests ──
    base = os.path.join(RES, 'detection', 'baseline.json')
    if os.path.exists(base):
        runs = json.load(open(base, encoding='utf-8'))['runs']
        all_t = set().union(*(r['tests'] for r in runs))
        unstable = sorted(t for t in all_t if any(r['tests'].get(t, {}).get('status') != 'passed' for r in runs))
        macro('Unstable', len(unstable))
        macro('BaselineRuns', len(runs))
        if unstable:
            lvl = {t: next(r['tests'][t]['level'] for r in runs if t in r['tests']) for t in unstable}
            save('tab-unstable.tex', table(
                'Testy niestabilne w~uruchomieniach kodu bez defektu', 'tab:wyn-niestabilne',
                '|p{0.75\\textwidth}|l|', ['Test', 'Poziom'],
                [[f'\\texttt{{{tex(t)}}}', LEVEL_NAMES[lvl[t]]] for t in unstable], size='\\footnotesize'))

    # ── time ──
    times = load_times()
    T = {v: [d['wall_clock_seconds'] for d in runs] for v, runs in times.items()}
    T = {v: T[v] for v in variants if v in T and len(T[v]) > 1}
    if T:
        med = {v: statistics.median(t) for v, t in T.items()}
        tests_cmp = {v: mann_whitney(T[v], T['W0']) for v in T if v != 'W0'} if 'W0' in T else {}
        adj = holm({v: x[0] for v, x in tests_cmp.items()}) if tests_cmp else {}
        rows = []
        for v, t in T.items():
            lo, hi = bootstrap_ci(t)
            q = statistics.quantiles(t, n=4)
            row = [v, len(t), num(med[v]), f'{num(lo)}--{num(hi)}', f'{num(q[0])}--{num(q[2])}']
            if v in tests_cmp and 'W0' in med:
                p, a12 = tests_cmp[v]
                ch = (med[v] - med['W0']) / med['W0']
                row += [signed(med[v] - med['W0']), signed(100 * ch, 1) + '\\%',
                        '$<0{,}001$' if adj[v] < 0.001 else num(adj[v], 3), num(a12, 2)]
                macro(f'Change{roman(v)}', signed(100 * ch, 1) + '\\%')
            else:
                row += ['--'] * 4
            rows.append(row)
            macro(f'T{roman(v)}', num(med[v]))
        save('tab-time.tex', table(
            'Czas wykonania testów regresyjnych w~pipeline CI/CD [s]', 'tab:wyn-czas', '|l|r|r|r|r|r|r|r|r|',
            ['Wariant', '$n$', 'Mediana', '95\\% PU', 'Q1--Q3', 'Różnica', 'Zmiana', '$p$', '$\\hat{A}_{12}$'], rows,
            'PU: przedział ufności mediany (bootstrap). Różnica i~zmiana: względem mediany W0. $p$: test '
            'Manna-Whitneya z~poprawką Holma.', size='\\footnotesize'))

        # pipeline jobs
        order = ['Unit tests', 'Integration tests', 'API tests', 'Frontend build', 'UI and E2E tests']
        present = {j['name'] for runs in times.values() for d in runs for j in d['jobs'] if j['name'] != 'Variant plan'}
        jobs = [j for j in order if j in present] + sorted(present - set(order))
        names = {'Unit tests': 'Jednostkowe', 'Integration tests': 'Integracyjne', 'API tests': 'API',
                 'Frontend build': 'Frontend', 'UI and E2E tests': 'UI i~E2E'}
        rows = []
        for v in T:
            per = {}
            for d in times[v]:
                for j in d['jobs']:
                    per.setdefault(j['name'], []).append(j['seconds'])
            rows.append([v] + [num(statistics.median(per[j])) if j in per else '--' for j in jobs])
        save('tab-jobs.tex', table(
            'Mediana czasu zadań pipeline\'u CI/CD w~badanych wariantach [s]', 'tab:wyn-zadania',
            '|l|' + 'r|' * len(jobs), ['Wariant'] + [names.get(j, tex(j)) for j in jobs], rows))

        # box plot
        plots = []
        for i, (v, t) in enumerate(T.items(), 1):
            q = statistics.quantiles(t, n=4)
            plots.append(f'\\addplot+[boxplot prepared={{median={med[v]:.1f}, lower quartile={q[0]:.1f}, '
                         f'upper quartile={q[2]:.1f}, lower whisker={min(t):.1f}, upper whisker={max(t):.1f}}}, '
                         f'black, solid] coordinates {{}};')
        save('fig-time.tex', '\n'.join([
            '\\begin{figure}[htbp]', '\\centering', '\\begin{tikzpicture}',
            '\\begin{axis}[width=0.9\\textwidth, height=6cm, boxplot/draw direction=y, ylabel={czas wykonania [s]},',
            f'  xtick={{{",".join(str(i) for i in range(1, len(T) + 1))}}}, xticklabels={{{",".join(T)}}},',
            '  ymajorgrids, /pgf/number format/use comma]', *plots, '\\end{axis}', '\\end{tikzpicture}',
            '\\caption{Rozkład czasu wykonania testów regresyjnych w~badanych wariantach}', '\\label{fig:wyn-czas}',
            '\\vspace{1ex}', '', SRC, '\\end{figure}']) + '\n')

    # ── W6 and the Pareto front ──
    sel_path = os.path.join(RES, 'selection.json')
    sel = json.load(open(sel_path, encoding='utf-8')) if os.path.exists(sel_path) else None
    if sel:
        names = {'ilp': 'programowanie całkowitoliczbowe', 'greedy': 'metoda zachłanna',
                 'heuristic': 'heurystyka dwuetapowa'}
        rows = [[names.get(k, k), num(x['seconds']), num(x['tests']), pct(x['E_selected']), pct(x['E_all']),
                 f'{x["folds_ok"]}/{x["folds"]}'] for k, x in sel['validation'].items()]
        note = ''
        if 'W6' in T:
            note = (f'Przewidywany czas W6: {num(sel["W6"]["seconds"])}~s, zmierzona mediana: '
                    f'{num(statistics.median(T["W6"]))}~s.')
            macro('PredictedWsix', num(sel['W6']['seconds']))
        save('tab-w6.tex', table(
            'Walidacja krzyżowa metod doboru testów', 'tab:wyn-w6', '|l|r|r|r|r|c|',
            ['Metoda', '$\\hat{T}$ [s]', 'Testy', '$E$ (wybrane)', '$E$ (wszystkie)', 'Warunek'], rows,
            '$\\hat{T}$: przewidywany czas wykonania; $E$: skuteczność na defektach niewykorzystanych przy doborze, '
            'średnio z~foldów; warunek: liczba foldów, w~których spełniony jest warunek zachowania wykrywalności. '
            + note, size='\\footnotesize'))
    if T and E:
        pts = [(statistics.median(T[v]), 100 * E[v], v) for v in T if v in E]
        lines = ['\\begin{figure}[htbp]', '\\centering', '\\begin{tikzpicture}',
                 '\\begin{axis}[width=0.85\\textwidth, height=7cm, xlabel={mediana czasu wykonania [s]},',
                 '  ylabel={skuteczność $E(S)$ [\\%]}, grid=major, /pgf/number format/use comma,',
                 '  legend style={at={(0.5,-0.22)}, anchor=north, font=\\footnotesize}, legend cell align=left]',
                 '\\addplot[only marks, mark=*, nodes near coords, point meta=explicit symbolic,',
                 '  every node near coord/.style={font=\\footnotesize, anchor=south west}]',
                 '  coordinates {' + ' '.join(f'({t:.1f},{e:.2f})[{v}]' for t, e, v in pts) + '};',
                 '\\addlegendentry{warianty (pomiar)}']
        if sel and sel.get('pareto'):
            n = sel['all_tests']['defects']
            front = sorted((x['seconds'], 100 * x['detected'] / n) for x in sel['pareto'])
            lines += ['\\addplot[dashed, mark=o] coordinates {' + ' '.join(f'({t:.1f},{e:.2f})' for t, e in front) + '};',
                      '\\addlegendentry{front Pareto modelu ILP (czas przewidywany)}']
        if 'W0' in E:
            lines += [f'\\addplot[dotted, domain={min(p[0] for p in pts) * 0.9:.0f}:{max(p[0] for p in pts) * 1.05:.0f}]'
                      f' {{{100 * (E["W0"] - args.delta):.2f}}};',
                      '\\addlegendentry{próg $E(S_0)-\\delta$}']
        lines += ['\\end{axis}', '\\end{tikzpicture}',
                  '\\caption{Czas wykonania i~skuteczność wykrywania defektów badanych wariantów}',
                  '\\label{fig:wyn-pareto}', '\\vspace{1ex}', '', SRC, '\\end{figure}']
        save('fig-pareto.tex', '\n'.join(lines) + '\n')

    save('values.tex', '% Values from the experiment results (results_latex.py); use in the text: \\wtEWzero etc.\n'
         + '\n'.join(macros) + '\n')
    print(f'Written to {out_dir}: ' + ', '.join(written))


def roman(v):
    """Variant name in a LaTeX macro (no digits): W0 -> Wzero, W1 -> Wone..."""
    words = ['zero', 'one', 'two', 'three', 'four', 'five', 'six']
    return 'W' + words[int(v[1:])] if v[1:].isdigit() and int(v[1:]) < len(words) else v


if __name__ == '__main__':
    main()
