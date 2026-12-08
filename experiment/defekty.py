"""Wprowadzanie defektów z katalogu do kodu WildTracker (po jednym naraz).

Uruchamiać z katalogu głównego repozytorium:
  python3 experiment/defekty.py list              # lista defektów
  python3 experiment/defekty.py check             # czy każde miejsce defektu istnieje w kodzie dokładnie raz
  python3 experiment/defekty.py apply D-BL01      # wprowadza defekt (zapamiętuje oryginał)
  python3 experiment/defekty.py revert            # przywraca kod sprzed wprowadzenia defektu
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
            print(f"{d['id']}: miejsce defektu występuje {n} razy w {d['file']}")
    print('OK' if not bad else f'{bad} defektów wymaga aktualizacji katalogu')
    return bad == 0


def apply(defect_id):
    if os.path.exists(STATE):
        sys.exit('Inny defekt jest już wprowadzony; najpierw: defekty.py revert')
    d = next((x for x in load() if x['id'] == defect_id), None)
    if d is None:
        sys.exit(f'Nie ma defektu {defect_id}')
    path = os.path.join(ROOT, d['file'])
    raw = open(path, 'rb').read()
    bom = raw.startswith(b'\xef\xbb\xbf')
    text = raw.decode('utf-8-sig')
    if text.count(d['find']) != 1:
        sys.exit(f"{defect_id}: miejsce defektu nie występuje w {d['file']} dokładnie raz")
    # the original bytes are kept as they are, so revert restores the file exactly (BOM, line endings)
    json.dump({'id': defect_id, 'file': d['file'], 'original': base64.b64encode(raw).decode()},
              open(STATE, 'w', encoding='utf-8'))
    changed = text.replace(d['find'], d['replace']).encode('utf-8')
    open(path, 'wb').write((b'\xef\xbb\xbf' if bom else b'') + changed)
    print(f"wprowadzono {defect_id}: {d['description']}")


def revert():
    if not os.path.exists(STATE):
        print('brak wprowadzonego defektu')
        return
    s = json.load(open(STATE, encoding='utf-8'))
    open(os.path.join(ROOT, s['file']), 'wb').write(base64.b64decode(s['original']))
    os.remove(STATE)
    print(f"przywrócono kod sprzed {s['id']}")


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
    else:
        sys.exit(__doc__)
