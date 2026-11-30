using Il2CppInterop.Runtime;
using Nivalis.InventorySystem;
using UnityEngine;

namespace NivalisModdingToolkit;

internal static class ItemSnapshot
{
    public static object Capture(Action<string> log)
    {
        int skipped = 0;
        var loaded = Resources.FindObjectsOfTypeAll(Il2CppType.Of<ItemType>());
        var items = new List<ItemRow>();
        foreach (var obj in loaded)
        {
            try
            {
                var item = obj.Cast<ItemType>();
                if (item == null) continue;
                var text = item.locObjRef?.Obj;
                items.Add(new ItemRow(item.GetInstanceID(), item.guid?.guid, item.ArticyGuid,
                    item.name, text?.displayName ?? item.Name, text?.description,
                    float.IsFinite(item.basePrice) ? item.basePrice : null,
                    item.isPlayerStorable, item.isUseable, item.isEquippable, item.isIngredient,
                    item.isFurniture, item.isFish));
            }
            catch (Exception error)
            {
                skipped++;
                log($"Could not inspect loaded item definition: {error.Message}");
            }
        }

        var inventories = new List<PlayerInventoryRow>();
        foreach (var obj in Resources.FindObjectsOfTypeAll(Il2CppType.Of<PlayerInventory>()))
        {
            try
            {
                var inventory = obj.Cast<PlayerInventory>();
                if (inventory == null) continue;
                var go = inventory.gameObject;
                if (!go.scene.IsValid() || !go.scene.isLoaded) continue;
                var container = inventory._items;
                var stacks = container == null ? null : container._items;
                bool initialized = stacks != null;
                var owned = new Dictionary<int, OwnedItemRow>();
                if (stacks != null)
                {
                    // Direct backing fields avoid refresh, decay, or GetOrCreate operations.
                    for (var node = stacks.First; node != null; node = node.Next)
                    {
                        try
                        {
                            var stack = node.Value;
                            var item = stack?._type;
                            var instances = stack?._instanceData;
                            if (item == null || instances == null)
                                throw new InvalidOperationException("Inventory stack has no item type or instance collection.");
                            int id = item.GetInstanceID();
                            if (owned.TryGetValue(id, out var previous))
                                owned[id] = previous with { Quantity = previous.Quantity + instances.Count, StackCount = previous.StackCount + 1 };
                            else
                                owned.Add(id, new OwnedItemRow(id, item.guid?.guid, item.name, instances.Count, 1));
                        }
                        catch (Exception error)
                        {
                            skipped++;
                            log($"Could not inspect player inventory stack: {error.Message}");
                        }
                    }
                }
                var entries = owned.Values.OrderBy(item => item.AssetName, StringComparer.Ordinal).ThenBy(item => item.ItemInstanceId).ToArray();
                inventories.Add(new PlayerInventoryRow(inventory.GetInstanceID(), go.name, go.scene.name,
                    go.activeInHierarchy, initialized, inventory._money, entries.Length, entries.Sum(item => item.Quantity), entries));
            }
            catch (Exception error)
            {
                skipped++;
                log($"Could not inspect player inventory: {error.Message}");
            }
        }

        return new
        {
            CapturedAt = DateTimeOffset.Now,
            Scope = "Currently loaded ItemType assets; not an exhaustive game catalog. Display text uses the game's current localization and may be unavailable.",
            Available = loaded.Length > 0,
            Skipped = skipped,
            Count = items.Count,
            Items = items.OrderBy(item => item.AssetName, StringComparer.Ordinal).ThenBy(item => item.InstanceId).ToArray(),
            InventoryScope = "Existing PlayerInventory components in loaded scenes, including inactive components; excludes venue, shop, and other storage containers. MoneyRaw and BasePriceRaw preserve the native stored units.",
            InventoryAvailable = inventories.Any(inventory => inventory.Initialized),
            InventoryCount = inventories.Count,
            PlayerInventories = inventories.OrderBy(inventory => inventory.InstanceId).ToArray()
        };
    }

    private sealed record ItemRow(int InstanceId, string? Guid, string? ArticyGuid, string AssetName,
        string? DisplayName, string? Description, float? BasePriceRaw, bool IsPlayerStorable, bool IsUseable,
        bool IsEquippable, bool IsIngredient, bool IsFurniture, bool IsFish);

    private sealed record OwnedItemRow(int ItemInstanceId, string? ItemGuid, string AssetName, long Quantity, int StackCount);

    private sealed record PlayerInventoryRow(int InstanceId, string ObjectName, string Scene, bool Active,
        bool Initialized, int MoneyRaw, int DistinctItemCount, long TotalQuantity, OwnedItemRow[] Items);
}
