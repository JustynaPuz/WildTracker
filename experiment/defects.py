"""Injecting defects from the catalog into the WildTracker code (one at a time).

Run from the repository root:
  python3 experiment/defects.py list              # list of defects
  python3 experiment/defects.py check             # does every defect location occur in the code exactly once
  python3 experiment/defects.py apply D-BL01      # injects a defect (remembers the original)
  python3 experiment/defects.py revert            # restores the code from before the injection
  python3 experiment/defects.py export            # regenerates defect-catalog.md from defects.json
  CI=true python3 experiment/defects.py apply-all # all defects at once (CI only: to check compilation; irreversible)
"""
import base64, json, os, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CATALOG = os.path.join(ROOT, 'experiment', 'defects.json')
STATE = os.path.join(ROOT, 'experiment', '.applied-defect.json')


def load():
    return json.load(open(CATALOG, encoding='utf-8'))['defects']


def read(path):
    with open(path, encoding='utf-8-sig') as f:
        return f.read()


def check():
    bad = 0
    for d in load():
        n = read(os.path.join(ROOT, d['file'])).count(d['find'])
        if n != 1:
            bad += 1
            print(f"{d['id']}: the defect location occurs {n} times in {d['file']}")
    print('OK' if not bad else f'{bad} defects need a catalog update')
    return bad == 0


def apply(defect_id):
    if os.path.exists(STATE):
        sys.exit('Another defect is already injected; first: defects.py revert')
    d = next((x for x in load() if x['id'] == defect_id), None)
    if d is None:
        sys.exit(f'No such defect: {defect_id}')
    path = os.path.join(ROOT, d['file'])
    raw = open(path, 'rb').read()
    bom = raw.startswith(b'\xef\xbb\xbf')
    text = raw.decode('utf-8-sig')
    if text.count(d['find']) != 1:
        sys.exit(f"{defect_id}: the defect location does not occur in {d['file']} exactly once")
    # the original bytes are kept as they are, so revert restores the file exactly (BOM, line endings)
    json.dump({'id': defect_id, 'file': d['file'], 'original': base64.b64encode(raw).decode()},
              open(STATE, 'w', encoding='utf-8'))
    changed = text.replace(d['find'], d['replace']).encode('utf-8')
    open(path, 'wb').write((b'\xef\xbb\xbf' if bom else b'') + changed)
    print(f"injected {defect_id}: {d['description']}")


def revert():
    if not os.path.exists(STATE):
        print('no defect injected')
        return
    s = json.load(open(STATE, encoding='utf-8'))
    open(os.path.join(ROOT, s['file']), 'wb').write(base64.b64decode(s['original']))
    os.remove(STATE)
    print(f"restored the code from before {s['id']}")


def apply_all():
    """Injects all defects at once to check that the code compiles. Irreversible (use git checkout)."""
    if os.environ.get('CI') != 'true':
        sys.exit('apply-all changes files irreversibly; run it only in CI (CI=true)')
    for d in load():
        path = os.path.join(ROOT, d['file'])
        raw = open(path, 'rb').read()
        bom = raw.startswith(b'\xef\xbb\xbf')
        text = raw.decode('utf-8-sig')
        if text.count(d['find']) != 1:
            sys.exit(f"{d['id']}: the defect location does not occur in {d['file']} exactly once (after the earlier defects)")
        open(path, 'wb').write((b'\xef\xbb\xbf' if bom else b'') + text.replace(d['find'], d['replace']).encode('utf-8'))
    print(f'injected all defects: {len(load())}')


CATALOG_INTRO = """# Catalog of defects injected into WildTracker

The catalog is the basis of the experiment: every defect is injected into the code separately
(`python3 experiment/defects.py apply <ID>`), the full regression test suite is run without stopping at the first
failure, the failed tests are recorded and the code is restored (`defects.py revert`). The results form the
test x defect detection matrix. This file is generated from `defects.json` (`defects.py export`).

## Construction rules

- {n} defects in {c} categories; the categories correspond to application areas, not to test levels.
- Every defect is one small change in one place of the code (the `find` field occurs in the file exactly once), described in `defects.json`.
- The defects are modelled on typical mistakes made by programmers; the change class follows Zhao et al. (2017): data, computation, interface, logic/control. The category "Frontend-backend integration" corresponds to the integration defects described by Gregor et al. (2025).
- The catalog was prepared from the application code and the requirements matrix, **without running the tests and without stating the expected detection level**, so that the defects are not fitted to the existing test suite. The level at which a defect is detected is a result of the experiment.
- Every defect must keep the code compilable (checked by the `catalog` job of the experiment-detection.yml workflow); defects that do not compile would be detected trivially by the build itself.
- Severity: critical (security, data loss), major (a main function works incorrectly), minor (edge case, presentation).
"""


def export():
    import collections
    cat = json.load(open(CATALOG, encoding='utf-8'))
    ds, names = cat['defects'], cat['categories']
    out = [CATALOG_INTRO.format(n=len(ds), c=len(names)), '## Summary', '',
           '| Category | Count | critical | major | minor |', '|---|---|---|---|---|']
    tot = collections.Counter()
    for k, name in names.items():
        sev = collections.Counter(d['severity'] for d in ds if d['category'] == k)
        out.append(f"| {name} | {sum(sev.values())} | {sev['critical']} | {sev['major']} | {sev['minor']} |")
        tot.update(sev)
    out.append(f"| **Total** | **{len(ds)}** | **{tot['critical']}** | **{tot['major']}** | **{tot['minor']}** |")
    zh = collections.Counter(d['zhao'] for d in ds)
    ly = collections.Counter(d['layer'] for d in ds)
    out += ['', 'Classes after Zhao et al.: ' + ', '.join(f'{k} {v}' for k, v in zh.most_common()) + '.', '',
            'Layers: ' + ', '.join(f'{k} {v}' for k, v in ly.most_common()) + '.']
    for k, name in names.items():
        out += ['', f'## {name}', '', '| ID | Description | File | Requirements | Class | Severity |', '|---|---|---|---|---|---|']
        for d in ds:
            if d['category'] == k:
                out.append(f"| {d['id']} | {d['description']} | `{d['file']}` | {', '.join(d['reqs'])} | {d['zhao']} | {d['severity']} |")
    open(os.path.join(ROOT, 'experiment', 'defect-catalog.md'), 'w', encoding='utf-8').write('\n'.join(out) + '\n')
    print('written experiment/defect-catalog.md')


if __name__ == '__main__':
    cmd = sys.argv[1] if len(sys.argv) > 1 else 'list'
    if cmd == 'list':
        for d in load():
            print(f"{d['id']:9} {d['severity']} {d['layer']:14} {d['description']}")
    elif cmd == 'check':
        sys.exit(0 if check() else 1)
    elif cmd == 'apply':
        apply(sys.argv[2])
    elif cmd == 'revert':
        revert()
    elif cmd == 'apply-all':
        apply_all()
    elif cmd == 'export':
        export()
    else:
        sys.exit(__doc__)
