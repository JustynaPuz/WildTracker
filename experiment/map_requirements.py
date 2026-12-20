"""Assignment of WildTracker tests to requirements (requirements x levels matrix).

Rules: first the file (functional area), then keywords in the test name.
Every test gets at least one functional requirement; permission tests additionally get N1.
"""
import json, os, re, csv, sys
from collections import defaultdict

REQ = {
    'F01': 'Account registration',
    'F02': 'Login, logout and session',
    'F03': 'Protection against unauthenticated access',
    'F04': 'Browsing and searching animals',
    'F05': 'Adding an animal',
    'F06': 'Editing an animal',
    'F07': 'Deleting an animal',
    'F08': 'Movement trail and last sighting of an animal',
    'F09': 'Creating a sighting report',
    'F10': 'Editing a report',
    'F11': 'Searching and filtering reports',
    'F12': 'Report status workflow',
    'F13': 'Deleting a report',
    'F14': 'Observation notes',
    'F15': 'Statistics and dashboard',
    'F16': 'Sightings map',
    'F17': 'User management',
    'N1': 'Role permissions (RBAC)',
    'N2': 'API contract and error handling',
    'N3': 'Data persistence and seed data',
}
LEVELS = ['unit', 'integration', 'api', 'ui', 'e2e']

def kw(name, pairs, default):
    out = set()
    for pat, reqs in pairs:
        if re.search(pat, name, re.I):
            out |= set(reqs)
    return out or set(default)

ANIMAL_OPS = [(r'movement|trail|lastseen|last_seen|MarkSeen', ['F08']),
              (r'create|add|toentity|identifier', ['F05']),
              (r'update|edit', ['F06']),
              (r'delete', ['F07']),
              (r'get|search|list|filter|todto|pag', ['F04'])]
REPORT_OPS = [(r'lastseen|last_seen|movement', ['F08']),
              (r'approve|reject|resolve|transition|status|requiresaction', ['F12']),
              (r'delete', ['F13']),
              (r'update|edit|observation_time|UpdateObservation', ['F10']),
              (r'create|constructor|toentity|coordinat|future|unknown_animal', ['F09']),
              (r'search|filter|get|todto|(?<!up)date|pag', ['F11'])]

def map_test(level, f, name):
    n = f + ' ' + name
    r = set()
    # --- RBAC: always N1 + the operation
    rbac = re.search(r'rbac|forbidden|cannot|can see|can add|can edit|can delete|can approve|only see|access control|permissions|Non-admin|Users are not visible', n, re.I)
    if level == 'e2e':
        return {'animal-lifecycle': {'F05', 'F06', 'F07', 'F09', 'F12', 'F13', 'F16', 'N1'},
                'report-rejection': {'F09', 'F12', 'F13', 'F14', 'N1'},
                'role-promotion': {'F01', 'F02', 'F09', 'F13', 'F17', 'N1'},
                'account-deactivation': {'F01', 'F02', 'F17'},
                'admin-workflow': {'F05', 'F07', 'F09', 'F12', 'F13', 'F14', 'F15'},
                'new-user-journey': {'F01', 'F02', 'F04', 'N1'},
                'report-lifecycle': {'F09', 'F12', 'F13', 'N1'}}[re.search(r'e2e/([\w-]+)\.spec', f).group(1)]
    if re.search(r'navigation/', f):      # links behind the proxy, page for an unknown address
        return {'N2'}
    if re.search(r'ExceptionMiddleware', f):     # error handling and request cancellation
        r |= {'N2'}
    elif re.search(r'UtcDateTime', f):           # normalisation of the observation time
        r |= {'F09', 'F10'}
    elif re.search(r'ValidatorBoundary|EntityInvariant', f):   # validator limits and entity invariants
        kw_name = kw(name, [(r'Register|Login', ['F01', 'F02']),
                            (r'Animal', ['F05', 'F06']),
                            (r'Note', ['F14']),
                            (r'Report|Latitude|Longitude|Coordinates|LocationDetails|SightingReport', ['F09', 'F10']),
                            (r'transition|Resolve|status', ['F12'])], ['F09'])
        if re.search(r'Register', name): kw_name = {'F01'}
        elif re.search(r'Login', name): kw_name = {'F02'}
        r |= kw_name
    elif re.search(r'Notes|ObservationNote|notes', f):
        r |= {'F14'}
    elif re.search(r'Stats|dashboard|stats', f):
        r |= {'F15'}
    elif re.search(r'map\.spec', f):
        r |= {'F16'}
    elif re.search(r'Users|UserService|UserMapper|UserValidator|users\.spec', f):
        r |= {'F17'}
    elif re.search(r'AppUser', f):
        r |= kw(name, [(r'role|deactivat|activate', ['F17']), (r'email|ordered', ['F01'])], ['F01'])
    elif re.search(r'JwtValidation|protected-routes|session\.spec', f):
        r |= {'F03'}
    elif re.search(r'Login|login', f):
        r |= {'F17'} if re.search(r'Users are not visible', name) else {'F02'}
    elif re.search(r'Register|register', f):
        r |= {'F01'}
    elif re.search(r'AuthService|AuthValidator', f):
        r |= kw(name, [(r'register', ['F01']), (r'login', ['F02'])], ['F02'])
    elif re.search(r'BcryptPasswordHasher', f):
        r |= {'F01', 'F02'}
    elif re.search(r'JwtTokenService', f):
        r |= {'F02', 'F03'}
    elif re.search(r'animals\.trail', f):
        r |= {'F08'}
    elif re.search(r'Animal|animals', f):
        if re.search(r'Users page', name): r |= {'F17'}
        elif re.search(r'movement|trail', name, re.I): r |= {'F08'}
        elif re.search(r'Search|listing', f): r |= {'F04'}
        elif re.search(r'animals\.validation', f): r |= {'F05'}
        else: r |= kw(name, ANIMAL_OPS, ['F04'])
    elif re.search(r'Report|reports|SightingReport', f):
        if re.search(r'Search|listing', f): r |= {'F11'}
        elif re.search(r'StatusTransition|workflow', f): r |= {'F12'}
        elif re.search(r'Hateoas', f): r |= {'F12', 'N2'}
        elif re.search(r'CreateReport', f): r |= kw(name, [(r'last_seen', ['F08'])], ['F09'])
        elif re.search(r'UpdateReport', f): r |= {'F10'}
        elif re.search(r'New Report button', name): r |= {'F09'}
        elif re.search(r'reports\.validation', f): r |= kw(name, [(r'date|From|To date', ['F11'])], ['F09'])
        else: r |= kw(name, REPORT_OPS, ['F11'])
    elif re.search(r'Coordinates|LocationDetails', f):
        r |= {'F09', 'F10'}
    elif re.search(r'SightingReportFilter|SearchRequest', f):
        r |= kw(name, [(r'Animal', ['F04']), (r'Sighting|DateRange', ['F11'])], ['F11'])
    elif re.search(r'Paging|PagedResult|PagingEdge|Pagination', f):
        r |= {'F04', 'F11', 'N2'}
    elif re.search(r'OpenApiContract|ProblemDetails|Health', f):
        r |= {'N2'}
    elif re.search(r'DataSeeder', f):
        r |= {'N3'}
    if level == 'integration':
        r |= {'N3'}
    if rbac:
        r |= {'N1'}
    if re.search(r'returns_4\d\d|validation_error|problem', name, re.I) and level == 'api':
        r |= {'N2'}
    return r

def main():
    here = os.path.dirname(os.path.abspath(__file__))
    os.chdir(here)
    rows = json.load(open('tests.json', encoding='utf-8'))
    matrix = defaultdict(lambda: defaultdict(int))
    out = []
    for t in rows:
        reqs = map_test(t['level'], t['file'], t['name'])
        if not reqs:
            print('NOT ASSIGNED:', t['level'], t['file'], t['name'], file=sys.stderr)
        for q in reqs:
            matrix[q][t['level']] += t['cases']
        out.append({**t, 'reqs': ' '.join(sorted(reqs))})
    with open('tests-requirements.csv', 'w', newline='', encoding='utf-8') as fh:
        w = csv.DictWriter(fh, fieldnames=['level', 'file', 'name', 'cases', 'reqs'])
        w.writeheader(); w.writerows(out)
    json.dump({q: dict(matrix[q]) for q in REQ}, open('requirements-matrix.json', 'w'), indent=1)
    print('| ID | Requirement | ' + ' | '.join(LEVELS) + ' |')
    print('|---|---|' + '---:|' * len(LEVELS))
    for q, name in REQ.items():
        print(f'| {q} | {name} | ' + ' | '.join(str(matrix[q].get(l, 0) or '–') for l in LEVELS) + ' |')

if __name__ == '__main__':
    main()
