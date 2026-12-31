using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using ShimmerChest.Furniture;

namespace ShimmerChest;

internal static class TileUtils
{
    internal static Point16 ChestOrigin(int i, int j)
    {
        Tile tile = Main.tile[i, j];
        return new Point16(i - tile.TileFrameX % 36 / 18, j - tile.TileFrameY % 36 / 18);
    }

    internal static bool TryGetChest(int i, int j, out ShimmerChestTileEntity chest)
    {
        chest = null;
        if (!WorldGen.InWorld(i, j, 0))
            return false;

        Tile tile = Main.tile[i, j];
        return tile.HasTile && TileLoader.GetTile(tile.TileType) is StorageChestTile
            && TryGetChest(ChestOrigin(i, j), out chest);
    }

    internal static bool TryGetChest(Point16 position, out ShimmerChestTileEntity chest)
    {
        if (TileEntity.ByPosition.TryGetValue(position, out TileEntity entity)
            && entity is ShimmerChestTileEntity found
            && found.IsTileValidForEntity(position.X, position.Y))
        {
            chest = found;
            return true;
        }

        chest = null;
        return false;
    }
}
