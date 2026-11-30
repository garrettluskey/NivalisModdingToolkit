"""Read-only integration checks for the game-data getters."""
from datetime import datetime
import json
from urllib.error import HTTPError
from urllib.request import Request, urlopen

BASE = 'http://127.0.0.1:18940'


def request(path, method='GET', headers=None):
    try:
        response = urlopen(Request(BASE + path, method=method, headers=headers or {}), timeout=15)
    except HTTPError as error:
        response = error
    with response:
        assert response.headers.get_content_type() == 'application/json'
        assert response.headers.get('Access-Control-Allow-Origin') is None
        assert response.headers.get('Cache-Control') == 'no-store'
        return response.status, json.load(response)


def main():
    status, health = request('/health')
    assert status == 200
    for name in ('quests', 'dialogue', 'items', 'recipes'):
        assert name in health['Capabilities'], name
        path = '/' + name
        status, data = request(path)
        assert status == 200, (path, status, data)
        assert isinstance(data['Available'], bool), data
        assert isinstance(data['Scope'], str) and data['Scope']
        assert isinstance(data['Skipped'], int) and data['Skipped'] >= 0
        datetime.fromisoformat(data['CapturedAt'])
        rows = data['Conversations'] if name == 'dialogue' else data[name.title()]
        assert isinstance(rows, list) and data['Count'] == len(rows)
        print(f'PASS {path}: available={data["Available"]}, count={len(rows)}, skipped={data["Skipped"]}')
        for method, headers, expected in (
            ('POST', {'X-Nivalis-Toolkit': '1'}, 405),
            ('GET', {'Origin': 'https://example.org'}, 403),
        ):
            status, error = request(path, method, headers)
            assert status == expected and isinstance(error['Error'], str), (path, status, error)
        print(f'PASS {path}: mutation and cross-origin requests rejected')


if __name__ == '__main__':
    main()
