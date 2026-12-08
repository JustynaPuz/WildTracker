"""Wspólne funkcje skryptów eksperymentu: identyfikatory testów, poziomy i odczyt wyników.

Identyfikator testu (taki sam w macierzy wykrywalności, czasach testów i wariantach):
  * testy .NET:       <pełna nazwa klasy>.<nazwa metody>; przypadki [TestCase] jednej metody tworzą jeden test
                      (metoda wykrywa defekt, jeśli zawiedzie którykolwiek jej przypadek),
  * testy Playwright: <plik względem katalogu tests> › <opisy describe> › <tytuł> (format opcji --test-list).
"""
import json
import os
import re
import xml.etree.ElementTree as ET

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EXP = os.path.join(ROOT, 'experiment')
UI_DIR = os.path.join(ROOT, 'Tests', 'WildTracker.UI.Tests')
LEVELS = ['unit', 'integration', 'api', 'ui', 'e2e']
LEVEL_NAMES = {'unit': 'jednostkowe', 'integration': 'integracyjne', 'api': 'API', 'ui': 'UI', 'e2e': 'E2E'}
SETUP_FILE = 'auth.setup.ts'   # logowanie trzech ról przez interfejs; zależność każdego testu UI i E2E

TRX_NS = {'t': 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}


def level_of(test_id):
    if test_id.startswith('WildTracker.Unit.Tests.'):
        return 'unit'
    if test_id.startswith('WildTracker.Integration.Tests.Persistence.'):
        return 'integration'
    if test_id.startswith('WildTracker.Integration.Tests.'):
        return 'api'
    if test_id.startswith('ui/e2e/'):
        return 'e2e'
    return 'ui'   # pozostałe testy Playwright, w tym logowanie z auth.setup.ts


def _seconds(value):
    m = re.match(r'(\d+):(\d+):(\d+(?:\.\d+)?)', value or '')
    return int(m[1]) * 3600 + int(m[2]) * 60 + float(m[3]) if m else 0.0


def merge(results, test_id, status, seconds):
    """Łączy przypadki jednej metody: failed wygrywa z passed, passed ze skipped; czasy się sumują."""
    rank = {'failed': 3, 'passed': 2, 'skipped': 1, 'not_run': 0}
    old = results.get(test_id)
    if old is None:
        results[test_id] = {'level': level_of(test_id), 'status': status, 'seconds': round(seconds, 3)}
    else:
        if rank[status] > rank[old['status']]:
            old['status'] = status
        old['seconds'] = round(old['seconds'] + seconds, 3)


def read_trx(path, results):
    root = ET.parse(path).getroot()
    classes = {}
    for test in root.iterfind('.//t:UnitTest', TRX_NS):
        method = test.find('t:TestMethod', TRX_NS)
        if method is not None:
            classes[test.get('id')] = method.get('className', '')
    for r in root.iterfind('.//t:UnitTestResult', TRX_NS):
        name = re.sub(r'\(.*$', '', r.get('testName', '?'), flags=re.S)   # bez argumentów przypadku
        cls = classes.get(r.get('testId'), '')
        cls = cls.split(',')[0]   # część adapterów dopisuje nazwę zestawu
        test_id = name if name.startswith(cls + '.') or not cls else f'{cls}.{name}'
        outcome = r.get('outcome', '')
        status = {'Passed': 'passed', 'Failed': 'failed', 'Error': 'failed', 'Timeout': 'failed',
                  'Aborted': 'failed'}.get(outcome, 'skipped')
        merge(results, test_id, status, _seconds(r.get('duration')))


def playwright_tests(report):
    """Zwraca listę (identyfikator, projekt, status, sekundy) z raportu JSON Playwrighta (wynik lub --list)."""
    out = []

    def walk(suite, titles):
        for spec in suite.get('specs', []):
            test_id = ' › '.join([spec['file']] + titles + [spec['title']])
            for t in spec.get('tests', []):
                runs = t.get('results', [])
                if not runs:
                    status = 'not_run'
                else:
                    last = runs[-1].get('status')
                    status = {'passed': 'passed', 'skipped': 'skipped'}.get(last, 'failed')
                    if t.get('status') == 'skipped':
                        status = 'skipped'
                seconds = sum(x.get('duration', 0) for x in runs) / 1000
                out.append((test_id, t.get('projectName', ''), status, seconds))
        for child in suite.get('suites', []):
            walk(child, titles + [child['title']])

    for top in report.get('suites', []):
        walk(top, [])   # najwyższy poziom to plik; jego tytuł jest już w spec['file']
    return out


def read_playwright(path, results, project='chromium'):
    report = json.load(open(path, encoding='utf-8'))
    for test_id, proj, status, seconds in playwright_tests(report):
        if proj in (project, 'setup'):
            merge(results, test_id, status, seconds)
    return report.get('errors', [])


def load_variants():
    return json.load(open(os.path.join(EXP, 'warianty.json'), encoding='utf-8'))['warianty']
