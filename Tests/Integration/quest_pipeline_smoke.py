"""Read-only checks for GET /quest-candidates and GET /mod-quests against the running mod."""
import json
from urllib.error import HTTPError
from urllib.request import Request, urlopen

BASE = 'http://127.0.0.1:18940'
RULES = {'vendor', 'no-name-display', 'has-story', 'in-conversation', 'no-head'}
STATUSES = {'resolved', 'absent', 'ineligible', 'ambiguous'}


def get(path):
    """Fetches one JSON endpoint."""
    with urlopen(BASE + path, timeout=20) as response:
        assert response.status == 200 and response.headers.get_content_type() == 'application/json'
        return json.load(response)


candidates = get('/quest-candidates')
assert candidates['Count'] == len(candidates['Npcs'])
assert candidates['EligibleCount'] == sum(row['Eligible'] for row in candidates['Npcs'])
for row in candidates['Npcs']:
    assert '(Clone)' not in row['PrefabKey']
    assert row['Eligible'] == (row['Rejection'] is None)
    assert row['Rejection'] is None or row['Rejection'] in RULES
    if row['HasStory']:
        assert not row['Eligible']
    identity = row['Identity']
    assert identity['Kind'] in {'person', 'selector'}
    assert (identity['PersonGuid'] is not None) == (identity['Kind'] == 'person')

quests = get('/mod-quests')
assert quests['Count'] == len(quests['Quests'])
for quest in quests['Quests']:
    assert isinstance(quest['Playable'], bool)
    if quest['Playable']:
        assert quest['Valid'] and quest['Runtime']['Playable']
        assert quest['PlayabilityReason'] is None
    else:
        assert quest['PlayabilityReason']
    if quest['Valid']:
        assert all(role['Status'] in STATUSES for role in quest['Roles'].values())

try:
    urlopen(Request(BASE + '/mod-quests', method='POST', headers={'X-Nivalis-Toolkit': '1'}), timeout=10)
    raise AssertionError('POST /mod-quests must be rejected')
except HTTPError as error:
    assert error.code == 405

print('PASS quest pipeline:', candidates['Count'], 'NPCs,', candidates['EligibleCount'], 'eligible,',
      candidates['PersonCount'], 'with Person;', quests['Count'], 'deployed specs')
