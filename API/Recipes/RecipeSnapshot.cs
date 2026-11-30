using Il2CppInterop.Runtime;
using Nivalis.CraftingSystem;
using Nivalis.InventorySystem;
using UnityEngine;

namespace NivalisModdingToolkit;

internal static class RecipeSnapshot
{
    public static object Capture(Action<string> log)
    {
        int skipped = 0;
        var recipes = new List<RecipeRow>();
        var meals = Resources.FindObjectsOfTypeAll(Il2CppType.Of<MealRecipeDefinition>());
        var ingredients = Resources.FindObjectsOfTypeAll(Il2CppType.Of<IngredientRecipeDefinition>());
        // Read existing discovery state; do not call Instance, GetRuntimeRecipe, or discovery methods.
        var database = MealDatabase._Instance_k__BackingField;
        var knownRecipes = database == null ? null : database.knownRecipes;
        bool knownStateAvailable = knownRecipes != null;
        var knownIds = new HashSet<int>();
        if (knownRecipes != null)
            foreach (var definition in knownRecipes)
                if (definition != null) knownIds.Add(definition.GetInstanceID());

        foreach (var obj in meals)
        {
            try
            {
                var definition = obj.Cast<MealRecipeDefinition>();
                var inputs = new List<InputRow>();
                if (definition.inputsNew != null)
                {
                    foreach (var input in definition.inputsNew)
                    {
                        if (input == null) throw new InvalidOperationException("Meal recipe contains a missing input slot.");
                        var tags = input.AllowedTags == null ? Array.Empty<string>() : input.AllowedTags
                            .Where(tag => tag != null)
                            .Select(tag => tag.name?.Obj?.text ?? tag.Cast<UnityEngine.Object>().name).ToArray();
                        inputs.Add(new InputRow(ReadItem(input.DefaultItem), input.Amount,
                            input.Slot.ToString(), input.ProcessingType.ToString(), tags));
                    }
                }
                var prerequisites = new List<RecipeReference>();
                if (definition.unlockPrerequisites != null)
                    foreach (var recipe in definition.unlockPrerequisites)
                        if (recipe != null) prerequisites.Add(new RecipeReference(recipe.GetInstanceID(), recipe.guid?.guid, recipe.name));
                int id = definition.GetInstanceID();
                recipes.Add(new RecipeRow(id, definition.guid?.guid, definition.name, "meal",
                    definition.recipeType.ToString(), definition.disabled, definition.playerOnly,
                    knownStateAvailable ? knownIds.Contains(id) : null, definition.unlockCost,
                    prerequisites.ToArray(), null, ReadAmount(definition.output), inputs.ToArray()));
            }
            catch (Exception error)
            {
                skipped++;
                log($"Could not inspect loaded meal recipe: {error.Message}");
            }
        }

        foreach (var obj in ingredients)
        {
            try
            {
                var definition = obj.Cast<IngredientRecipeDefinition>();
                var inputs = new List<InputRow>();
                if (definition.inputs != null)
                {
                    foreach (var input in definition.inputs)
                    {
                        if (input == null) throw new InvalidOperationException("Ingredient recipe contains a missing input.");
                        inputs.Add(new InputRow(ReadItem(input.type), input.amount, null, null, Array.Empty<string>()));
                    }
                }
                recipes.Add(new RecipeRow(definition.GetInstanceID(), null, definition.name, "ingredient",
                    null, null, null, null, null, Array.Empty<RecipeReference>(),
                    float.IsFinite(definition.cookingTime) ? definition.cookingTime : null,
                    ReadAmount(definition.output), inputs.ToArray()));
            }
            catch (Exception error)
            {
                skipped++;
                log($"Could not inspect loaded ingredient recipe: {error.Message}");
            }
        }

        return new
        {
            CapturedAt = DateTimeOffset.Now,
            Scope = "Currently loaded meal and ingredient recipe definition assets, not an exhaustive catalog. Inputs are authored/default ingredients and exclude customized venue/runtime variants. Amounts preserve native recipe units.",
            Available = meals.Length + ingredients.Length > 0,
            Skipped = skipped,
            Count = recipes.Count,
            KnownStateAvailable = knownStateAvailable,
            KnownStateScope = "Known reflects membership in the existing MealDatabase discovery list for meal definitions only. Null means unavailable or not applicable; loaded does not mean known/unlocked.",
            Recipes = recipes.OrderBy(recipe => recipe.Kind, StringComparer.Ordinal)
                .ThenBy(recipe => recipe.AssetName, StringComparer.Ordinal).ThenBy(recipe => recipe.InstanceId).ToArray()
        };
    }

    private static ItemReference? ReadItem(ItemType? item) => item == null ? null :
        new(item.GetInstanceID(), item.guid?.guid, item.name, item.Name);

    private static OutputRow? ReadAmount(ItemTypeAmount? amount) => amount == null ? null :
        new(ReadItem(amount.type), amount.amount);

    private sealed record ItemReference(int InstanceId, string? Guid, string AssetName, string? DisplayName);
    private sealed record RecipeReference(int InstanceId, string? Guid, string AssetName);
    private sealed record InputRow(ItemReference? Item, int Amount, string? Slot, string? ProcessingType, string[] AllowedTags);
    private sealed record OutputRow(ItemReference? Item, int Amount);
    private sealed record RecipeRow(int InstanceId, string? Guid, string AssetName, string Kind,
        string? RecipeType, bool? Disabled, bool? PlayerOnly, bool? Known, int? UnlockCostRaw,
        RecipeReference[] UnlockPrerequisites, float? CookingTimeRaw, OutputRow? Output, InputRow[] Inputs);
}
