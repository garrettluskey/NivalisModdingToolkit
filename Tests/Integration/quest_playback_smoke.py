"""Live check that a deployed mod quest's current step opens in the native dialogue menu: POST /mod-quests/action talk,
then GET /mod-quests (Runtime.Menu, progress) and GET /dialogue/current (what the game's DialogueUI shows).
The API never picks replies: progress advances only when a player clicks the final reply in game. Session-only; never touches saves.

Usage: python Tests/Integration/quest_playback_smoke.py <slug> [--reset] [--screenshot FILE] [--wait SECONDS]
  --reset        reset this quest's session progress first (explicitly authorized tests only)
  --screenshot   save GET /screenshot once the menu is verified on screen
  --wait         then wait up to SECONDS for a manual click-through and report the outcome
"""
import argparse
import json
import pathlib
import time
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import Request, urlopen

BASE = 'http://127.0.0.1:18940'
REPO = pathlib.Path(__file__).resolve().parents[2]


def get(path):
    """Fetches one JSON endpoint."""
    with urlopen(BASE + path, timeout=20) as response:
        return json.load(response)


def quest_state(slug):
    """This quest's /mod-quests entry and the top-level runtime summary."""
    data = get('/mod-quests')
    quest = next((q for q in data['Quests'] if q.get('Id') == slug), None)
    assert quest is not None, f'{slug} is not deployed; run ./build.sh --quest {slug} --deploy'
    return quest, data['Runtime']


def act(**params):
    """Queues one runtime action and waits for its outcome (Runtime.LastCommand with the same nonce)."""
    for _ in range(50):
        try:
            request = Request(f'{BASE}/mod-quests/action?{urlencode(params)}', data=b'', method='POST', headers={'X-Nivalis-Toolkit': '1'})
            with urlopen(request, timeout=10) as response:
                nonce = json.load(response)['Nonce']
            break
        except HTTPError as error:
            if error.code != 409:
                raise
            time.sleep(0.05)
    else:
        raise AssertionError('runtime stayed busy')
    for _ in range(100):
        last = get('/mod-quests')['Runtime']['LastCommand']
        if last and last.get('Nonce') == nonce:
            return last['Result']
        time.sleep(0.05)
    raise AssertionError(f'no outcome for {params}')


def progress(slug):
    """Compact (status, step) progress of the quest."""
    runtime = quest_state(slug)[0]['Runtime']
    return runtime['Status'], runtime['Step']


def rendered_menu(line, seconds=3.0):
    """Runtime.Menu once it reports Rendered and /dialogue/current shows the same text in a visible window, else None."""
    deadline = time.monotonic() + seconds
    while time.monotonic() < deadline:
        menu = get('/mod-quests')['Runtime']['Menu']
        player = get('/dialogue/current')['PlayerDialogue']
        current = player.get('Current') or {}
        if menu.get('Rendered') and player.get('IsVisible') and current.get('Text') == line:
            return menu, current
        time.sleep(0.1)
    return None


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('slug')
    parser.add_argument('--reset', action='store_true')
    parser.add_argument('--screenshot')
    parser.add_argument('--wait', type=float, default=0)
    args = parser.parse_args()
    slug = args.slug
    spec = json.loads((REPO / 'Quests' / slug / 'A4-spec.json').read_text(encoding='utf-8'))
    steps = {step['id']: step for step in spec['steps']}
    if args.reset:
        assert act(action='reset', quest=slug) == 'reset'
    quest, runtime = quest_state(slug)
    assert runtime and runtime['Running'], 'Click-to-Hello playback is not running'
    assert not runtime['Menu'].get('MenuOpen'), 'a quest dialogue is already open'
    assert quest['Playable'], f"not playable: {quest['PlayabilityReason']}"
    before = progress(slug)
    step = steps[before[1]]
    log = []

    others = [role for role in spec['npcs'] if role != step['npc']]
    if others:
        result = act(action='talk', quest=slug, role=others[0])
        assert result in ('nothing-to-say', 'reminder') or result.startswith('suppressed'), result
        if get('/mod-quests')['Runtime']['Menu'].get('MenuOpen'):
            log.append(f'{others[0]} offered a reminder; close it in game, then rerun')
            print('\n'.join(log))
            return
        assert progress(slug) == before
        log.append(f'talk to {others[0]} (not current): {result}, no progress')

    result = act(action='talk', quest=slug, role=step['npc'])
    assert result == 'step', f'menu not opened: {result}'
    shown = rendered_menu(step['lines'][0])
    assert shown, f"menu opened but not verified on screen: {get('/mod-quests')['Runtime']['Menu']}"
    menu, current = shown
    log.append(f"{step['id']} on {step['npc']}: menu rendered, speaker {current.get('SpeakerName')!r}, line {menu['CurrentLine']}/{menu['LineCount']}")
    assert progress(slug) == before, 'opening the menu must not advance progress'
    assert act(action='talk', quest=slug, role=step['npc']) == 'suppressed: quest-dialogue'
    log.append('second talk while open: suppressed, no progress')
    if args.screenshot:
        with urlopen(BASE + '/screenshot', timeout=20) as response:
            pathlib.Path(args.screenshot).write_bytes(response.read())
        log.append(f'screenshot: {args.screenshot}')

    if args.wait > 0:
        log.append(f'waiting up to {args.wait:.0f} s for a manual click-through in game')
        deadline = time.monotonic() + args.wait
        while time.monotonic() < deadline and get('/mod-quests')['Runtime']['Menu'].get('MenuOpen'):
            time.sleep(0.5)
        after = progress(slug)
        event = get('/mod-quests')['Runtime']['LastEvent']
        log.append(f'after: progress {before} -> {after}, last event {event}')
    else:
        log.append('menu left open for manual play: click through in game; the step advances only on the final reply')
    print('\n'.join(log))
    print(f'PASS quest menu opened: {slug}/{step["id"]}')


if __name__ == '__main__':
    main()
