"""Read-only checks of loaded recipe definitions and separate discovery state."""
import json
from urllib.request import urlopen

with urlopen('http://127.0.0.1:18940/recipes', timeout=15) as response:
    assert response.status == 200
    assert response.headers.get_content_type() == 'application/json'
    snapshot = json.load(response)

assert isinstance(snapshot['Available'], bool)
assert isinstance(snapshot['KnownStateAvailable'], bool)
assert snapshot['Skipped'] >= 0
assert snapshot['Count'] == len(snapshot['Recipes'])
assert len({recipe['InstanceId'] for recipe in snapshot['Recipes']}) == snapshot['Count']
for recipe in snapshot['Recipes']:
    assert recipe['Kind'] in {'meal', 'ingredient'}
    assert isinstance(recipe['AssetName'], str)
    assert isinstance(recipe['Inputs'], list)
    if recipe['Kind'] == 'ingredient' or not snapshot['KnownStateAvailable']:
        assert recipe['Known'] is None
    else:
        assert isinstance(recipe['Known'], bool)
    if recipe['Output'] is not None:
        assert isinstance(recipe['Output']['Amount'], int)
    for ingredient in recipe['Inputs']:
        assert isinstance(ingredient['Amount'], int)
        assert isinstance(ingredient['AllowedTags'], list)
        if ingredient['Item'] is not None:
            assert isinstance(ingredient['Item']['InstanceId'], int)
            assert isinstance(ingredient['Item']['AssetName'], str)
if not snapshot['Available']:
    assert snapshot['Count'] == 0
print('PASS recipes:', snapshot['Count'], 'definitions;', snapshot['Skipped'],
      'skipped; known state available=', snapshot['KnownStateAvailable'])
