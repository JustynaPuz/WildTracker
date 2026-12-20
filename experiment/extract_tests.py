"""List of all WildTracker tests with their level and number of cases -> tests.json.

Run from the repository root:  python3 experiment/extract_tests.py
.NET tests are read from the sources ([Test], [TestCase], [TestCaseSource] attributes),
Playwright tests from `playwright test --list` (requires installed node_modules).
"""
import json, os, re, subprocess

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TESTS = os.path.join(ROOT, 'Tests')
UI = os.path.join(TESTS, 'WildTracker.UI.Tests')


def values_cases(src, start):
    """Number of parameter combinations from [Values] (NUnit); start = position after the '(' of the signature."""
    depth, i = 1, start
    while depth and i < len(src):
        depth += {'(': 1, ')': -1}.get(src[i], 0)
        i += 1
    total = 1
    for args, kind in re.findall(r'\[Values(?:\((.*?)\))?\]\s*([\w.?]+)', src[start:i - 1], re.S):
        if args:
            total *= len(args.split(','))
        elif kind == 'bool':
            total *= 2
        else:
            members = re.search(r'enum\s+' + kind + r'\s*\{([^}]*)\}', src)
            if not members:
                raise SystemExit(f'Enum {kind} not found for [Values]')
            total *= len([x for x in members.group(1).split(',') if x.strip()])
    return total


def dotnet_tests():
    rows = []
    for root, dirs, files in os.walk(TESTS):
        dirs[:] = [d for d in dirs if d not in ('bin', 'obj', 'node_modules')]
        for f in files:
            if not f.endswith('.cs'):
                continue
            path = os.path.join(root, f)
            src = open(path, encoding='utf-8-sig').read()
            for m in re.finditer(r'((?:\s*\[[^\]]*\]\s*)+)\s*public\s+(?:async\s+)?[\w<>]+\s+(\w+)\s*\(', src):
                attrs, name = m.groups()
                n_case = len(re.findall(r'\[TestCase\b', attrs))
                n_test = len(re.findall(r'\[Test\b', attrs))
                source = re.search(r'TestCaseSource\(nameof\((\w+)\)', attrs)
                if not (n_case or n_test or source):
                    continue
                cases = n_case or 1
                if source:
                    name_src = source.group(1)
                    body = (re.search(name_src + r'\(\)\s*\{(.*?)\n\s*\}', src, re.S)
                            or re.search(name_src + r'\s*=\s*(.*?);', src, re.S))
                    if body:
                        # "yield return new TestCaseData(...)" is one case, so do not count both words
                        cases = max(1, len(re.findall(r'yield return', body.group(1)))
                                    or len(re.findall(r'new TestCaseData|new object\[\]', body.group(1))))
                if not n_case and not source:
                    cases = values_cases(src, m.end())
                rel = os.path.relpath(path, TESTS).replace(os.sep, '/')
                level = 'unit' if 'Unit.Tests' in rel else ('integration' if '/Persistence/' in rel else 'api')
                rows.append(dict(level=level, file=rel, name=name, cases=cases))
    return rows


def playwright_tests():
    out = subprocess.run(['npx', 'playwright', 'test', '--list', '--project=chromium'],
                         cwd=UI, capture_output=True, text=True, env={**os.environ, 'CI': ''}).stdout
    rows = []
    for line in out.splitlines():
        m = re.match(r'\s*\[chromium\] › (\S+):\d+:\d+ › (.*)', line)
        if m:
            f, name = m.groups()
            rows.append(dict(level='e2e' if '/e2e/' in f else 'ui', file=f, name=name, cases=1))
    return rows


if __name__ == '__main__':
    rows = dotnet_tests() + playwright_tests()
    json.dump(rows, open(os.path.join(ROOT, 'experiment', 'tests.json'), 'w', encoding='utf-8'), indent=0, ensure_ascii=False)
    totals = {}
    for r in rows:
        totals[r['level']] = totals.get(r['level'], 0) + r['cases']
    print(totals, 'total:', sum(totals.values()))
