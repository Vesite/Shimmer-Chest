using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace ShimmerChest.Furniture;

public class ShimmeredChest : StyledStorageChestTile
{
    protected override int VanillaTile => TileID.Containers;
}

public class ShimmeredChest2 : StyledStorageChestTile
{
    protected override int VanillaTile => TileID.Containers2;
}

public abstract class StyledStorageChestTile : StorageChestTile
{
    protected abstract int VanillaTile { get; }
    public override string Texture => $"Terraria/Images/Tiles_{VanillaTile}";

    protected override int GetChestItem(int style) => global::ShimmerChest.ShimmerChest.GetVariant(VanillaTile, style);

    protected override bool EmitsWirePulse(int style) =>
        VanillaTile == TileID.Containers2 && (uint)style < Chest.chestItemSpawn2.Length
        && Chest.chestItemSpawn2[style] == ItemID.DeadMansChest;

    public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
    {
        Tile tile = Main.tile[i, j];
        if (tile.IsTileInvisible)
            return;

        var origin = TileUtils.ChestOrigin(i, j);
        var piece = new Point((i - origin.X) * 16, (j - origin.Y) * 16);
        Texture2D texture = TextureAssets.Tile[Type].Value;
        int height = Math.Min(piece.Y == 0 ? 16 : 18, texture.Height - tile.TileFrameY);
        var frame = new Rectangle(tile.TileFrameX, tile.TileFrameY, 16, height);
        Color light = tile.IsTileFullbright ? Color.White : Lighting.GetColor(i, j);
        float brightness = Math.Max(light.R, Math.Max(light.G, light.B)) / 255f;
        Vector2 screenOffset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
        Vector2 position = new Vector2(i * 16, j * 16) - Main.screenPosition + screenOffset;
        ShimmerChestVisuals.Draw(spriteBatch, texture, frame, position, 1f, piece, new Point(32, 34),
            (origin.X * 0.13f + origin.Y * 0.17f) % 1f, brightness);
    }
}
