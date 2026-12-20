"""Shared helpers of the experiment scripts: test identifiers, levels and reading of test results.

Test identifier (the same in the detection matrix, the test times and the variants):
  * .NET tests:       <full class name>.<method name>; the [TestCase] cases of one method form one test
                      (the method detects a defect if any of its cases fails),
  * Playwright tests: <file relative to the tests directory> › <describe titles> › <title> (the --test-list format).
"""
import json
import os
import re
import xml.etree.ElementTree as ET

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EXP = os.path.join(ROOT, 'experiment')
UI_DIR = os.path.join(ROOT, 'Tests', 'WildTracker.UI.Tests')
LEVELS = ['unit', 'integration', 'api', 'ui', 'e2e']
LEVEL_NAMES = {'unit': 'unit', 'integration': 'integration', 'api': 'API', 'ui': 'UI', 'e2e': 'E2E'}
SETUP_FILE = 'auth.setup.ts'   # login of the three roles through the UI; a dependency of every UI and E2E test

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
    return 'ui'   # the other Playwright tests, including the login from auth.setup.ts


def _seconds(value):
    m = re.match(r'(\d+):(\d+):(\d+(?:\.\d+)?)', value or '')
    return int(m[1]) * 3600 + int(m[2]) * 60 + float(m[3]) if m else 0.0


def merge(results, test_id, status, seconds):
    """Merges the cases of one method: failed beats passed, passed beats skipped; the times are summed."""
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
        name = re.sub(r'\(.*$', '', r.get('testName', '?'), flags=re.S)   # without the case arguments
        cls = classes.get(r.get('testId'), '')
        cls = cls.split(',')[0]   # some adapters append the assembly name
        test_id = name if name.startswith(cls + '.') or not cls else f'{cls}.{name}'
        outcome = r.get('outcome', '')
        status = {'Passed': 'passed', 'Failed': 'failed', 'Error': 'failed', 'Timeout': 'failed',
                  'Aborted': 'failed'}.get(outcome, 'skipped')
        merge(results, test_id, status, _seconds(r.get('duration')))


def playwright_tests(report):
    """Returns a list of (identifier, project, status, seconds) from a Playwright JSON report (result or --list)."""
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
        walk(top, [])   # the top level is the file; its title is already in spec['file']
    return out


def read_playwright(path, results, project='chromium'):
    report = json.load(open(path, encoding='utf-8'))
    for test_id, proj, status, seconds in playwright_tests(report):
        if proj in (project, 'setup'):
            merge(results, test_id, status, seconds)
    return report.get('errors', [])


def load_variants():
    return json.load(open(os.path.join(EXP, 'variants.json'), encoding='utf-8'))['variants']
