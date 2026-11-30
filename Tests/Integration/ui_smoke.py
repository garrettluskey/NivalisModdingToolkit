"""Live API checks. --navigate-settings opts into reversible native menu navigation."""
import argparse
import json
from pathlib import Path
import struct
import time
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import Request, urlopen
import zlib

BASE = 'http://127.0.0.1:18940'


def request(path, method='GET', headers=None):
    try:
        response = urlopen(Request(BASE + path, method=method, headers=headers or {}), timeout=15)
    except HTTPError as error:
        response = error
    with response:
        content = response.read()
        assert response.headers.get('Access-Control-Allow-Origin') is None
        if response.headers.get_content_type() == 'image/png':
            return response.status, content
        assert response.headers.get_content_type() == 'application/json'
        return response.status, json.loads(content)


def snapshot():
    status, value = request('/ui')
    assert status == 200, value
    return value


def command(view, action, **args):
    query = urlencode(dict(action=action, snapshot=view['SnapshotId'], **args))
    status, result = request('/ui/action?' + query, 'POST', {'X-Nivalis-Toolkit': '1'})
    assert status == 200, (status, result)
    return query


def wait_for(predicate):
    deadline = time.monotonic() + 5
    while time.monotonic() < deadline:
        view = snapshot()
        if predicate(view):
            return view
        time.sleep(0.05)
    raise AssertionError('UI did not reach the expected state within five seconds')


def named(view, name):
    return next(control for control in view['Controls'] if control['Name'] == name)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--navigate-settings', action='store_true')
    parser.add_argument('--output', type=Path, default=Path('.tools/api-screenshot.png'))
    args = parser.parse_args()
    view = snapshot()
    assert len({c['Id'] for c in view['Controls']}) == len(view['Controls'])
    assert view['CoordinateOrigin'] == 'top-left'
    print('PASS UI snapshot:', len(view['Controls']), 'controls')

    for path, method, headers, expected in [
        ('/ui/action?action=open-settings', 'GET', {}, 405),
        ('/ui/action?action=open-settings', 'POST', {}, 403),
        ('/ui/action?action=open-settings', 'POST', {'X-Nivalis-Toolkit': '1'}, 400),
        ('/ui/action?action=open-settings', 'POST', {'X-Nivalis-Toolkit': '1', 'Origin': 'https://example.org'}, 403),
        ('/ui/action?' + urlencode(dict(action='open-settings', snapshot='0' * 32)), 'POST', {'X-Nivalis-Toolkit': '1'}, 409),
    ]:
        status, result = request(path, method, headers)
        assert status == expected and isinstance(result['Error'], str), (status, result)
    print('PASS UI method/header/origin/argument/stale-snapshot rejection')

    if args.navigate_settings:
        opened = not any(panel['Type'] == 'SettingsPanel' for panel in view['Panels'])
        original_tab = None
        try:
            if opened:
                command(snapshot(), 'open-settings')
            view = wait_for(lambda v: any(c['Name'] == 'ModulesToggle' and c['CanClick'] for c in v['Controls']))
            original_tab = next(c['Name'] for c in view['Controls'] if c['Name'].endswith('Toggle') and c['IsOn'])
            query = command(view, 'click', id=named(view, 'ModulesToggle')['Id'])
            status, _ = request('/ui/action?' + query, 'POST', {'X-Nivalis-Toolkit': '1'})
            assert status == 409, 'replayed click must not execute twice'
            view = wait_for(lambda v: any(c['Name'] == 'Click-to-Hello' and c['CanClick'] for c in v['Controls']))
            assert named(view, 'ModulesToggle')['IsOn']
            command(view, 'select', id=named(view, 'GameplayToggle')['Id'])
            view = snapshot()
            assert named(view, 'GameplayToggle')['Selected']
            command(view, 'submit')
            view = wait_for(lambda v: named(v, 'GameplayToggle')['IsOn'])
            command(view, 'click', id=named(view, 'ModulesToggle')['Id'])
            view = wait_for(lambda v: any(c['Name'] == 'Click-to-Hello' and c['CanClick'] for c in v['Controls']))
            command(view, 'select', id=named(view, 'NPC Inspector')['Id'])
            view = snapshot()
            query = urlencode(dict(action='move', snapshot=view['SnapshotId'], direction='down'))
            status, result = request('/ui/action?' + query, 'POST', {'X-Nivalis-Toolkit': '1'})
            after = snapshot()
            if status == 409:
                assert 'Focus was restored' in result['Error']
                assert named(after, 'NPC Inspector')['Selected']
            else:
                assert status == 200, result
                assert any(c['Selected'] and c['CanSelect'] for c in after['Controls'])
            print('PASS native tab clicks, stale replay, focus selection, submit, and guarded directional navigation')
            save_screenshot(args.output)
        finally:
            view = snapshot()
            if original_tab:
                target = named(view, original_tab)
                if not target['IsOn']:
                    command(view, 'click', id=target['Id'])
                    wait_for(lambda v: named(v, original_tab)['IsOn'])
            if opened:
                command(snapshot(), 'close-settings')
                wait_for(lambda v: not any(panel['Type'] == 'SettingsPanel' for panel in v['Panels']))
            print('Restored original Settings visibility and tab')
    else:
        save_screenshot(args.output)


def save_screenshot(path):
    status, png = request('/screenshot')
    assert status == 200 and isinstance(png, bytes), (status, png)
    assert png[:8] == b'\x89PNG\r\n\x1a\n'
    offset, kinds = 8, []
    while offset < len(png):
        length = struct.unpack('>I', png[offset:offset + 4])[0]
        kind = png[offset + 4:offset + 8]
        body = png[offset + 8:offset + 8 + length]
        crc = struct.unpack('>I', png[offset + 8 + length:offset + 12 + length])[0]
        assert zlib.crc32(kind + body) == crc
        kinds.append(kind)
        offset += length + 12
    assert offset == len(png) and kinds[0] == b'IHDR' and b'IDAT' in kinds and kinds[-1] == b'IEND'
    width, height = struct.unpack('>II', png[16:24])
    assert width > 0 and height > 0
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(png)
    print(f'PASS screenshot PNG and chunk checksums: {width}x{height}; {path}')


if __name__ == '__main__':
    main()
