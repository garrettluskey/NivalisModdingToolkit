"""Read-only live checks for dialogue catalog paging, filters, and optional graphs."""
import json
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import urlopen


def get(**query):
    url = 'http://127.0.0.1:18940/dialogue?' + urlencode(query)
    try:
        response = urlopen(url, timeout=30)
    except HTTPError as error:
        response = error
    with response:
        return response.status, json.load(response)


def page(**query):
    status, result = get(**query)
    assert status == 200, (status, result)
    assert isinstance(result['Available'], bool) and result['Skipped'] >= 0
    assert result['Count'] == len(result['Conversations']) <= result['Limit']
    assert result['Total'] >= result['Count']
    assert result['HasMore'] == (result['Offset'] + result['Limit'] < result['Total'])
    return result


first = page(limit=2)
assert all(row['Graph'] is None for row in first['Conversations'])
second = page(offset=2, limit=2)
assert not ({row['Id'] for row in first['Conversations']} & {row['Id'] for row in second['Conversations']})
print('PASS catalog paging:', first['CatalogCount'], 'indexed definitions;', first['Skipped'], 'skipped')

for row in first['Conversations']:
    selected = page(id=row['Id'], includeNodes='true', limit=1)
    assert selected['Total'] == 1 and selected['Conversations'][0]['Id'] == row['Id']
    graph = selected['Conversations'][0]['Graph']
    assert graph is not None and isinstance(graph['Complete'], bool)
    assert len(graph['Nodes']) <= graph['NodeLimit']
    assert graph['Complete'] == (not graph['Truncated'] and not graph['UnsupportedTypes'])
    assert all(isinstance(node['Id'], str) for node in graph['Nodes'])
    assert page(search=row['Id'])['Total'] >= 1
    if row['SpeakerTechnicalNames']:
        speaker = row['SpeakerTechnicalNames'][0]
        filtered = page(speaker=speaker, limit=10)
        assert all(any(speaker.lower() in name.lower() for name in item['SpeakerTechnicalNames'])
                   for item in filtered['Conversations'])
    for reference in selected['Conversations'][0]['QuestReferences'][:1]:
        quest_id = reference['QuestId'] or reference['QuestArticyId']
        related = page(id=row['Id'], questId=quest_id, limit=1)
        assert related['Total'] == 1
        assert all(link['QuestId'] == quest_id or link['QuestArticyId'] == quest_id
                   for link in related['Conversations'][0]['QuestReferences'])
print('PASS exact IDs, metadata search, speaker filtering, and bounded graph detail')

for kind in ['story', 'standalone', 'ambient']:
    assert all(row['Kind'] == kind for row in page(kind=kind, limit=3)['Conversations'])
assert page(id='no-such-conversation')['Count'] == 0
for invalid in [dict(limit=0), dict(limit=101), dict(offset=-1), dict(kind='unknown'),
                dict(includeNodes='bad'), dict(includeNodes='true', limit=11), dict(unknown='filter')]:
    status, error = get(**invalid)
    assert status == 400 and isinstance(error['Error'], str), (status, error)
print('PASS kind filters, empty matches, and query rejection')
