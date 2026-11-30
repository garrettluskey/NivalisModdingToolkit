"""Read-only quest snapshot checks against the running mod."""
import json
from urllib.request import urlopen

with urlopen('http://127.0.0.1:18940/quests', timeout=15) as response:
    assert response.status == 200
    assert response.headers.get_content_type() == 'application/json'
    snapshot = json.load(response)

assert isinstance(snapshot['Available'], bool)
assert snapshot['Count'] == len(snapshot['Quests'])
assert snapshot['Skipped'] >= 0 and snapshot['SkippedObjectives'] >= 0
states = {'None', 'InProgress', 'Completed', 'Failed'}
keys = [(quest['Collection'], quest['Id']) for quest in snapshot['Quests']]
assert len(keys) == len(set(keys))
for quest in snapshot['Quests']:
    assert quest['Collection'] in {'active', 'completed'}
    assert quest['State'] in states
    assert isinstance(quest['Pinned'], bool) and isinstance(quest['Number'], int)
    for objective in quest['Objectives']:
        assert objective['Collection'] in {'active', 'completed', 'paused'}
        assert objective['State'] is None or objective['State'] in states
        assert isinstance(objective['TrackerInitialized'], bool)
        assert isinstance(objective['TargetCount'], int)
        assert objective['DialogueId'] is None or isinstance(objective['DialogueId'], str)
        assert objective['CompleteOnDialogueEnd'] is None or isinstance(objective['CompleteOnDialogueEnd'], bool)
        if objective['Type'] != 'DialogueQuest':
            assert objective['DialogueId'] is None and objective['CompleteOnDialogueEnd'] is None
        for progress in objective['Progress']:
            assert progress['Label'] is None or isinstance(progress['Label'], str)
            assert progress['Value'] is None or isinstance(progress['Value'], str)
if not snapshot['Available']:
    assert snapshot['Count'] == 0
print('PASS quests:', snapshot['Count'], 'records;', snapshot['Skipped'], 'quests and',
      snapshot['SkippedObjectives'], 'objectives skipped; available=', snapshot['Available'])
