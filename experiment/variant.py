"""Test run arguments for a chosen variant (used by the experiment-timing.yml workflow).

  python3 experiment/variant.py W2 levels              # e.g. unit=true ... e2e=false (for $GITHUB_OUTPUT)
  python3 experiment/variant.py W2 dotnet api          # dotnet test arguments, one per line
  python3 experiment/variant.py W2 playwright list.txt # file for --test-list; prints the number of tests

A variant with a test list (e.g. W6) restricts every level to the tests of the list; .NET tests are then
selected with an NUnit.Where expression (class and method), Playwright tests with the --test-list option.
"""
import json
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import EXP, LEVELS, SETUP_FILE, UI_DIR, level_of, load_variants, playwright_tests  # noqa: E402

NAMESPACE = {'integration': 'WildTracker.Integration.Tests.Persistence', 'api': 'WildTracker.Integration.Tests.API'}


def selection(variant):
    """None = the whole level; a set = only those tests; an empty set = the level is skipped."""
    sel = {lvl: (None if lvl in variant['levels'] else set()) for lvl in LEVELS}
    if variant.get('test_list'):
        path = os.path.join(EXP, variant['test_list'])
        if not os.path.exists(path):
            sys.exit(f'Missing file {path}: first determine the test list of the variant.')
        data = json.load(open(path, encoding='utf-8'))['tests']
        # "*" means the whole level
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
        sys.exit(f'Level {level} does not belong to the variant.')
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
        sys.exit(f'Unknown variant {name}; available: {", ".join(variants)}')
    sel = selection(variants[name])
    if what == 'levels':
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
