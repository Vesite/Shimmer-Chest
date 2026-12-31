using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent;
using Terraria.GameContent.Drawing;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace ShimmerChest.Furniture;

public class ShimmerChest : StorageChestTile
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        TileID.Sets.HasOutlines[Type] = true;
    }

    protected override int GetChestItem(int style) => ModContent.ItemType<Items.ShimmerChest>();
}

public abstract class StorageChestTile : ModTile
{
    protected abstract int GetChestItem(int style);
    protected virtual bool EmitsWirePulse(int style) => false;

    public override void SetStaticDefaults()
    {
        Main.tileContainer[Type] = true;
        Main.tileFrameImportant[Type] = true;
        Main.tileNoAttach[Type] = true;

        TileID.Sets.DisableSmartCursor[Type] = true;
        TileID.Sets.AvoidedByNPCs[Type] = true;
        TileID.Sets.IsAContainer[Type] = true;
        TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;
        TileID.Sets.PreventsTileHammeringIfOnTopOfIt[Type] = true;
        TileID.Sets.PreventsTileReplaceIfOnTopOfIt[Type] = true;
        TileID.Sets.PreventsSandfall[Type] = true;

        TileObjectData.newTile.CopyFrom(TileObjectData.Style2x2);
        TileObjectData.newTile.Origin = new Point16(0, 1);
        TileObjectData.newTile.CoordinateHeights = new[] { 16, 18 };
        TileObjectData.newTile.StyleHorizontal = true;
        TileObjectData.newTile.LavaDeath = false;
        TileObjectData.newTile.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide, 2, 0);
        TileObjectData.newTile.AnchorInvalidTiles = new int[]
        {
            TileID.MagicalIceBlock, TileID.Boulder, TileID.BouncyBoulder,
            TileID.LifeCrystalBoulder, TileID.RollingCactus
        };
        TileObjectData.newTile.HookPostPlaceMyPlayer =
            new PlacementHook(ModContent.GetInstance<ShimmerChestTileEntity>().Hook_AfterPlacement, -1, 0, false);
        TileObjectData.newTile.UsesCustomCanPlace = true;
        TileObjectData.addTile(Type);

        AddMapEntry(new Color(170, 157, 212), DefaultContainerName(0, 0), GetMapName);
    }

    public override LocalizedText DefaultContainerName(int frameX, int frameY) =>
        Language.GetText("Mods.ShimmerChest.Storage.Name");

    private string GetMapName(string fallback, int i, int j) =>
        TileUtils.TryGetChest(i, j, out var chest) && chest.CustomName.Length > 0
            ? chest.CustomName : GetChestName(fallback, i, j);

    private string GetChestName(string fallback, int i, int j)
    {
        int itemType = GetChestItem(TileObjectData.GetTileStyle(Main.tile[i, j]));
        return itemType > 0 ? Lang.GetItemNameValue(itemType) : fallback;
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => true;

    public override bool CanKillTile(int i, int j, ref bool blockDamaged) =>
        CanRemove(i, j);

    public override void KillTile(int i, int j, ref bool fail, ref bool effectOnly, ref bool noItem)
    {
        if (!CanRemove(i, j))
            fail = true;
    }

    public override bool CanExplode(int i, int j) => CanRemove(i, j);

    public override bool CanReplace(int i, int j, int tileTypeBeingPlaced) =>
        !TileUtils.TryGetChest(i, j, out var chest) || !chest.HasItems && !chest.HasFrame;

    private static bool CanRemove(int i, int j) =>
        !TileUtils.TryGetChest(i, j, out var chest) || !chest.HasItems;

    internal void PulseOnInteraction(Point16 position)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient
            && EmitsWirePulse(TileObjectData.GetTileStyle(Main.tile[position.X, position.Y])))
            Wiring.TripWire(position.X, position.Y, 2, 2);
    }

    public override void KillMultiTile(int i, int j, int frameX, int frameY)
    {
        var position = new Point16(i, j);
        if (TileEntity.ByPosition.TryGetValue(position, out TileEntity entity) && entity is ShimmerChestTileEntity chest)
            chest.DetachFrame();
        ModContent.GetInstance<ShimmerChestTileEntity>().Kill(i, j);
        if (!Main.dedServ)
            StoragePlayer.Local.CloseIfViewing(position);

        // Older versions used the vanilla chest container flags.
        Chest.DestroyChest(i, j);
    }

    public override void DrawEffects(int i, int j, SpriteBatch spriteBatch, ref TileDrawInfo drawData)
    {
        if (TileObjectData.IsTopLeft(i, j) && !Main.tile[i, j].IsTileInvisible
            && TileUtils.TryGetChest(new Point16(i, j), out var chest) && chest.DisplayItemType > ItemID.None)
            Main.instance.TilesRenderer.AddSpecialPoint(i, j, TileDrawing.TileCounterType.CustomNonSolid);
    }

    public override void SpecialDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (!TileUtils.TryGetChest(new Point16(i, j), out var chest) || chest.DisplayItemType <= ItemID.None)
            return;

        int itemType = chest.DisplayItemType;
        Main.instance.LoadItem(itemType);
        Texture2D texture = TextureAssets.Item[itemType].Value;
        Rectangle frame = Main.itemAnimations[itemType]?.GetFrame(texture) ?? texture.Bounds;
        Vector2 origin = new(frame.Width / 2f, frame.Height / 2f);
        Vector2 center = chest.Position.ToWorldCoordinates(16, 19) - Main.screenPosition;
        float scale = Math.Min(1f, 23f / Math.Max(frame.Width, frame.Height));
        Color light = Lighting.GetColor(i, j + 1);
        float brightness = Math.Max(light.R, Math.Max(light.G, light.B)) / 255f;

        spriteBatch.Draw(texture, center + new Vector2(1, 2), frame, Color.Black * (0.7f * brightness),
            0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.Draw(texture, center, frame, light, 0f, origin, scale, SpriteEffects.None, 0f);
    }

    public override bool RightClick(int i, int j)
    {
        Main.mouseRightRelease = false;
        if (!TileUtils.TryGetChest(i, j, out var chest))
            return false;

        var storage = StoragePlayer.Local;
        if (storage.Viewing == chest.Position)
        {
            storage.Close(clickedChest: true);
            SoundEngine.PlaySound(SoundID.MenuClose);
            return true;
        }

        storage.Open(chest.Position, GetChestName(DefaultContainerName(0, 0).Value, i, j));
        return true;
    }

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconText = string.Empty;
        player.cursorItemIconID = GetChestItem(TileObjectData.GetTileStyle(Main.tile[i, j]));
    }
}
