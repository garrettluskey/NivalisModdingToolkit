"""Read-only checks for the live current-dialogue and overhead-bubble snapshot."""
import json
from urllib.request import urlopen


with urlopen('http://127.0.0.1:18940/dialogue/current', timeout=10) as response:
    assert response.status == 200
    assert response.headers.get_content_type() == 'application/json'
    snapshot = json.load(response)

assert isinstance(snapshot['CapturedAt'], str) and isinstance(snapshot['Scope'], str)
assert isinstance(snapshot['Available'], bool)
assert isinstance(snapshot['Skipped'], int) and snapshot['Skipped'] >= 0
player = snapshot['PlayerDialogue']
for key in ['UiAvailable', 'IsOpen', 'IsVisible', 'IsPhoneCall']:
    assert isinstance(player[key], bool)
assert not player['IsVisible'] or (player['UiAvailable'] and player['IsOpen'])
assert player['IsOpen'] or player['Current'] is None
current = player['Current']
if current is not None:
    assert player['UiAvailable'] and player['IsOpen']
    choices = current['Choices']
    assert current['ChoiceCount'] == len(choices)
    assert len({choice['Index'] for choice in choices}) == len(choices)
    assert current['Text'] is None or isinstance(current['Text'], str)
    for choice in choices:
        assert isinstance(choice['ConditionEnabled'], bool)
        assert isinstance(choice['Visible'], bool) and isinstance(choice['Interactable'], bool)
        assert not choice['Interactable'] or choice['Visible']
        assert choice['ButtonInstanceId'] is None or isinstance(choice['ButtonInstanceId'], int)

bubbles = snapshot['OverheadBubbles']
assert snapshot['OverheadCount'] == len(bubbles)
assert len({bubble['CharacterInstanceId'] for bubble in bubbles}) == len(bubbles)
for bubble in bubbles:
    assert isinstance(bubble['Text'], str) and bubble['Text'].strip()
    assert isinstance(bubble['IsConversation'], bool) and isinstance(bubble['IsPlayerDialogue'], bool)
    assert set(bubble['Position']) == {'X', 'Y', 'Z'}

print('PASS dialogue:', 'open' if player['IsOpen'] else 'closed',
      len(bubbles), 'overhead bubbles;', snapshot['Skipped'], 'skipped')
