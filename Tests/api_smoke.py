"""Read-only integration checks against the running NPC inspector."""
import json
from urllib.error import HTTPError
from urllib.request import Request, urlopen

BASE = 'http://127.0.0.1:18940'


def request(path, method='GET', headers=None):
    try:
        response = urlopen(Request(BASE + path, method=method, headers=headers or {}), timeout=10)
    except HTTPError as error:
        response = error
    with response:
        assert response.headers.get_content_type() == 'application/json'
        assert response.headers.get('Access-Control-Allow-Origin') is None
        return response.status, json.load(response)


status, health = request('/health')
assert status == 200 and health['Status'] == 'ok' and health['ApiVersion'] == 1
print('PASS health:', health['BuildId'], health['ActiveScene'])

for path, inactive in [('/npcs', False), ('/npcs?includeInactive=true', True), ('/npcs?includeInactive=false', False)]:
    status, snapshot = request(path)
    assert status == 200 and snapshot['IncludeInactive'] is inactive
    rows = snapshot['Npcs']
    assert snapshot['Count'] == len(rows)
    assert len({row['InstanceId'] for row in rows}) == len(rows)
    assert inactive or all(row['Active'] for row in rows)
    assert all(set(row['Position']) == {'X', 'Y', 'Z'} for row in rows)
    print('PASS', path, snapshot['Count'], 'NPCs;', snapshot['Skipped'], 'skipped')

for path, method, headers, expected in [
    ('/npcs?includeInactive=invalid', 'GET', {}, 400),
    ('/missing', 'GET', {}, 404),
    ('/npcs', 'POST', {}, 405),
    ('/npcs', 'GET', {'Origin': 'https://example.com'}, 403),
]:
    status, error = request(path, method, headers)
    assert status == expected and isinstance(error['Error'], str), (status, error)
    print('PASS', method, path, expected)
