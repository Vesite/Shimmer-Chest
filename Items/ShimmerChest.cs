using Terraria.ModLoader;

namespace ShimmerChest.Items;

public class ShimmerChest : ModItem
{
    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<Furniture.ShimmerChest>());
        Item.width = 32;
        Item.height = 26;
        Item.value = 150;
    }
}
