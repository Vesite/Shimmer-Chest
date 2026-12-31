using Terraria.ModLoader;

namespace ShimmerChest.Items;

public class ShimmerChest : ModItem
{
    public override void SetStaticDefaults()
    {
        // This chest is kept for existing saves only.
        Item.ResearchUnlockCount = 0;
    }

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<Furniture.ShimmerChest>());
        Item.width = 32;
        Item.height = 26;
        Item.value = 150;
    }
}
