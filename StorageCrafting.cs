using System;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using ShimmerChest.Furniture;

namespace ShimmerChest;

public partial class StoragePlayer
{
    private Item[] preview;
    private List<Item> ingredients;
    private Recipe pendingRecipe;
    private int craftId;
    private ulong requestTick;
    private static bool findingRecipes;

    internal static void FindRecipes(On_Recipe.orig_FindRecipes original, bool delayed)
    {
        // Recipe.Create refreshes the list before it returns. Count the whole
        // remaining chest there, not just the stacks reserved for this one craft.
        bool previous = findingRecipes;
        findingRecipes = true;
        try
        {
            original(delayed);
        }
        finally
        {
            findingRecipes = previous;
        }
    }

    private void RefreshCraftingMaterials()
    {
        // Recipe discovery only counts items by type. Never enumerate the entire chest.
        if (View.Total <= 0)
            preview = null;
        else
        {
            if (preview == null || preview[0].type != View.ItemType)
                preview = new[] { new Item(View.ItemType) };
            preview[0].stack = (int)Math.Min(View.Total, int.MaxValue / 2);
        }
        Recipe.FindRecipes();
    }

    public override IEnumerable<Item> AddMaterialsForCrafting(out ItemConsumedCallback itemConsumedCallback)
    {
        itemConsumedCallback = null;
        if (!findingRecipes)
            return ingredients;
        if (preview == null || !ViewingChest || !Main.playerInventory || Player.chest != -1 || !InReach(Player, Viewing))
            return null;
        if (ingredients != null)
            preview[0].stack = (int)Math.Min(Math.Max(0, View.Total - UsedIngredients()), int.MaxValue / 2);
        return preview;
    }

    internal static int RequiredFromChest(Recipe recipe, int type)
    {
        long total = 0;
        foreach (Item material in recipe.requiredItem)
            if (material.type == type || recipe.AcceptedByItemGroups(type, material.type))
                total += material.stack;
        return (int)Math.Min(total, int.MaxValue);
    }

    internal static void CraftItem(On_Main.orig_CraftItem original, Recipe recipe)
    {
        StoragePlayer storage = Local;
        if (!storage.ViewingChest || storage.ingredients != null)
        {
            original(recipe);
            return;
        }
        if (storage.Waiting)
            return;

        int needed = storage.View.Total > 0 ? RequiredFromChest(recipe, storage.View.ItemType) : 0;
        if (needed <= 0)
        {
            original(recipe);
            return;
        }
        if (!InReach(storage.Player, storage.Viewing) || !TileUtils.TryGetChest(storage.Viewing, out var chest))
            return;

        int id = ++storage.craftId;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            storage.pendingRecipe = recipe;
            storage.requestTick = Main.GameUpdateCount;
            storage.Waiting = true;
            ShimmerChest.RequestCraft(storage.Viewing, id, recipe.RecipeIndex, storage.View.ItemType);
            return;
        }

        List<Item> items = chest.ReserveCraft(Main.myPlayer, id, needed);
        if (items != null)
            storage.UseIngredients(recipe, items, original, used => chest.FinishCraft(Main.myPlayer, id, used));
    }

    internal void CraftReady(Point16 position, int id, List<Item> items)
    {
        Recipe recipe = pendingRecipe;
        bool current = id == craftId && recipe != null && position == Viewing;
        if (current)
        {
            pendingRecipe = null;
            Waiting = false;
        }
        if (items == null)
            return;

        // Recheck after the network round trip. Never craft into a changed cursor
        // or spend ingredients after closing the chest or walking away.
        if (current && Main.GameUpdateCount - requestTick < 600 && Main.playerInventory
            && !Player.dead && Player.chest == -1 && InReach(Player, position)
            && TileUtils.TryGetChest(position, out _) && items[0].type == View.ItemType
            && (Main.mouseItem.IsAir || Main.mouseItem.type == recipe.createItem.type
                && Main.mouseItem.netID == recipe.createItem.netID
                && Main.mouseItem.stack <= Main.mouseItem.maxStack - recipe.createItem.stack))
        {
            Recipe.FindRecipes();
            if (Array.IndexOf(Main.availableRecipe, recipe.RecipeIndex, 0, Main.numAvailableRecipes) >= 0)
            {
                UseIngredients(recipe, items, Main.CraftItem, used => ShimmerChest.FinishCraft(position, id, used));
                return;
            }
        }
        ShimmerChest.FinishCraft(position, id, 0);
    }

    private int reservedAmount;

    private int UsedIngredients()
    {
        int used = reservedAmount;
        foreach (Item item in ingredients)
            used -= item.stack;
        return Math.Clamp(used, 0, reservedAmount);
    }

    private void UseIngredients(Recipe recipe, List<Item> items, On_Main.orig_CraftItem craft, Action<int> finish)
    {
        // Terraria consumes inventory first, then mutates these copies. Only commit
        // the amount actually used, including discounts such as the Alchemy Table.
        reservedAmount = 0;
        foreach (Item item in items)
            reservedAmount += item.stack;
        ingredients = items;
        try
        {
            craft(recipe);
        }
        finally
        {
            int used = UsedIngredients();
            ingredients = null;
            finish(used);
        }
    }

    private void CancelPendingCraft()
    {
        if (pendingRecipe != null)
            Waiting = false;
        pendingRecipe = null;
        preview = null;
    }
}
