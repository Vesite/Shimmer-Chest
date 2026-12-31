using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace ShimmerChest.Items;

public sealed class ShimmerChestRecipes : ModSystem
{
    public override void PostAddRecipes()
    {
        // Terraria checks decrafting progression before it checks direct Shimmer conversions.
        for (int i = 0; i < Recipe.numRecipes; i++)
        {
            Recipe recipe = Main.recipe[i];
            int source = recipe.createItem.type;
            int destination = ItemID.Sets.ShimmerTransformToItem[source];
            if (destination >= ItemID.Count && ItemLoader.GetItem(destination) is ShimmeredChestItem
                && ItemID.Sets.ShimmerTransformToItem[destination] == source)
                recipe.DisableDecraft();
        }
    }
}

[Autoload(false)]
internal sealed class ShimmeredChestItem(int vanillaItem, int vanillaTile, int style) : ModItem
{
    public override string Name => "Shimmered" + ItemID.Search.GetName(vanillaItem);
    public override string Texture => $"Terraria/Images/Item_{vanillaItem}";
    protected override bool CloneNewInstances => true;

    public override LocalizedText DisplayName => Language.GetOrRegister(
        $"Mods.ShimmerChest.Items.{Name}.DisplayName",
        () => Language.GetTextValue("Mods.ShimmerChest.Storage.Variant", Lang.GetItemNameValue(vanillaItem)));

    public override LocalizedText Tooltip => Language.GetText("Mods.ShimmerChest.Storage.Tooltip");

    public override void SetStaticDefaults()
    {
        if (ItemID.Sets.ShimmerTransformToItem[vanillaItem] < 0)
            ItemID.Sets.ShimmerTransformToItem[vanillaItem] = Type;
        ItemID.Sets.ShimmerTransformToItem[Type] = vanillaItem;
    }

    public override void SetDefaults()
    {
        int tile = vanillaTile == TileID.Containers
            ? ModContent.TileType<Furniture.ShimmeredChest>()
            : ModContent.TileType<Furniture.ShimmeredChest2>();
        Item.DefaultToPlaceableTile(tile, style);
        Item.width = 32;
        Item.height = 26;
        Item.value = 100;
    }

    public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        ShimmerChestVisuals.Draw(spriteBatch, TextureAssets.Item[Type].Value, frame, position - origin * scale,
            scale, Point.Zero, new Point(frame.Width, frame.Height), (vanillaItem * 0.137f) % 1f, drawColor.A / 255f);
    }
}
