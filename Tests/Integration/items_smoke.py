"""Read-only live checks for GET /items after loading a save or at the main menu."""
import json
from urllib.request import urlopen


with urlopen('http://127.0.0.1:18940/items', timeout=15) as response:
    assert response.status == 200
    assert response.headers.get_content_type() == 'application/json'
    snapshot = json.load(response)

assert isinstance(snapshot['Available'], bool)
assert isinstance(snapshot['InventoryAvailable'], bool)
assert snapshot['Skipped'] >= 0
assert snapshot['Count'] == len(snapshot['Items'])
assert len({item['InstanceId'] for item in snapshot['Items']}) == snapshot['Count']
assert snapshot['InventoryCount'] == len(snapshot['PlayerInventories'])
assert snapshot['InventoryAvailable'] == any(owner['Initialized'] for owner in snapshot['PlayerInventories'])
for owner in snapshot['PlayerInventories']:
    assert owner['DistinctItemCount'] == len(owner['Items'])
    assert owner['TotalQuantity'] == sum(item['Quantity'] for item in owner['Items'])
    assert len({item['ItemInstanceId'] for item in owner['Items']}) == owner['DistinctItemCount']
    assert all(item['Quantity'] >= 0 and item['StackCount'] > 0 for item in owner['Items'])
    assert owner['Initialized'] or not owner['Items']
print('PASS items:', snapshot['Count'], 'loaded definitions;', snapshot['InventoryCount'],
      'player inventories;', snapshot['Skipped'], 'skipped')
